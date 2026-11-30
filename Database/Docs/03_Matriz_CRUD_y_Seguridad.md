# 03 — Matriz CRUD y Seguridad (`NexTalentDb`)

El control de acceso en NexTalent implementa defensa en profundidad conforme a **RNF-04**, **RNF-05** y **RNF-06**: validación JWT y rol en API Gateway (YARP), verificación de propiedad de recurso (*resource ownership*, HTTP 403) en cada microservicio, y aislamiento físico de permisos por esquema en SQL Server (`Database/Scripts/02_Objetos_Extra.sql`).

---

## 1. Matriz de Privilegios en SQL Server (Mínimo Privilegio)

| Login / Usuario SQL | Esquemas Autorizados | Permisos Concedidos (`GRANT`) | Restricciones Explícitas (`DENY`) |
|---|---|---|---|
| `svc_identidad` | `[identidad]` | `SELECT`, `INSERT`, `UPDATE`, `DELETE` en `[identidad]` (incluye `token_verificacion_correo` y Outbox/Inbox). | `DENY UPDATE, DELETE` en `identidad.bitacora_moderacion_empresa`; sin acceso a otros esquemas. |
| `svc_vacantes` | `[vacantes]`, `[HangFireVacantes]` | `SELECT`, `INSERT`, `UPDATE`, `DELETE` en `[vacantes]`; `EXECUTE` en `vacantes.sp_BuscarVacantes`, `vacantes.sp_ContarFiltrosVacantes` y `vacantes.FiltroHabilidadTipo`; administración de colas en `[HangFireVacantes]` + `CREATE TABLE` (acotado al esquema con `ALTER`). | `DENY UPDATE, DELETE` en `vacantes.bitacora_moderacion`; sin acceso a `[identidad]`, `[postulaciones]` ni `[HangFire]`. |
| `svc_postulaciones` | `[postulaciones]` | `SELECT`, `INSERT`, `UPDATE`, `DELETE` en `[postulaciones]`; `UPDATE` en `postulaciones.folio_seq` (`NEXT VALUE FOR`). | `DENY UPDATE, DELETE` en `postulaciones.historial_estado` + trigger `TR_HistorialEstado_Inmutable`. |
| `svc_notificaciones` | `[notificaciones]`, `[HangFire]` | `SELECT`, `INSERT`, `UPDATE`, `DELETE` en `[notificaciones]` y administración de colas en `[HangFire]` + `CREATE TABLE` (acotado a `[HangFire]`). | Sin acceso a `identidad.candidato` (CURP/domicilio), `[HangFireVacantes]` ni a otros esquemas de dominio. |
| `dba_migrator` | Todos (solo despliegue) | `db_ddladmin`, `db_datareader`, `db_datawriter` para migraciones y `02_Objetos_Extra.sql`. | Uso exclusivo en CI/CD o mantenimiento; nunca asignado a contenedores API en ejecución. |

> **Decisión sobre `GRANT CREATE TABLE` (`svc_vacantes` y `svc_notificaciones`):** Se acepta para inicializar tablas de Hangfire (`PrepareSchemaIfNecessary = true`) porque en SQL Server `CREATE TABLE` solo surte efecto en esquemas donde el usuario posee `ALTER` (`[HangFireVacantes]` y `[HangFire]`, respectivamente), impidiendo crear tablas en `dbo` ni en otros esquemas. En despliegues endurecidos de producción, `dba_migrator` puede pre-inicializar Hangfire y revocar `CREATE TABLE` / `ALTER` posteriormente (`PrepareSchemaIfNecessary = false`).

> **Compatibilidad con Azure SQL Database (PaaS):** En `EngineEdition = 5`, `02_Objetos_Extra.sql` crea automáticamente **usuarios contenidos** (`CREATE USER ... WITH PASSWORD`) dentro de `NexTalentDb`, sin depender de logins en `master` ni de `CHECK_POLICY = OFF`.

---

## 2. Salvaguardas de Auditoría y Privacidad

1. **Inmutabilidad garantizada por motor (`THROW 51000`):** `postulaciones.historial_estado`, `vacantes.bitacora_moderacion` e `identidad.bitacora_moderacion_empresa` cuentan con triggers `INSTEAD OF UPDATE, DELETE` que bloquean modificaciones incluso bajo cuentas administrativas (`sa` / `sqladmin`).
2. **Minimización de datos personales en mensajería (RNF-06):** Ni los eventos de RabbitMQ ni `notificaciones.notificacion` ni las réplicas de `postulaciones` almacenan CURP, domicilio, CV ni contraseñas. Los códigos OTP de WhatsApp se almacenan únicamente como hash `HMAC-SHA256` (`varbinary(32)`) y los tokens de verificación de correo como hash (`token_hash`).
3. **Índice de respuesta antifantasma (`postulaciones.vw_IndiceRespuestaEmpresa`):** Excluye las postulaciones cerradas automáticamente por el sistema (`causa = 'VacanteCerrada'` o `cambiado_por IS NULL`), impidiendo que empresas inactivas obtengan un falso 100% de respuesta.
