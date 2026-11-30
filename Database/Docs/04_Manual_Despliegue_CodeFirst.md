# 04 — Manual de Despliegue Code-First (`NexTalentDb`)

Procedimiento reproducible para inicializar, migrar, optimizar, poblar y respaldar la base de datos de NexTalent bajo **Entity Framework Core Code-First** en SQL Server sobre Docker y **Azure SQL Database (PaaS)**.

---

## 4.1 Prerrequisitos y Configuración Segura

* **Herramientas:** .NET 10 SDK (`global.json`), Docker Desktop con Docker Compose v2, `dotnet-ef` (`dotnet tool restore`) y `sqlcmd`.
* **Sin credenciales en el repositorio:** Ningún `appsettings.json` ni fábrica de diseño almacena contraseñas reales. Copiar `.env.example` a `.env` y definir contraseñas locales.
* **Bandera `-I` obligatoria en `sqlcmd`:** Los índices filtrados de MassTransit e `Identidad` / `Notificaciones` requieren `SET QUOTED_IDENTIFIER ON`. Siempre incluir `-I` al invocar `sqlcmd`.

---

## 4.2 Aislamiento de Historial de Migraciones

Cada microservicio registra su `DbContext` aislando su tabla `__EFMigrationsHistory` en su propio esquema:

* `IdentidadDbContext` → `identidad.__EFMigrationsHistory`
* `VacantesDbContext` → `vacantes.__EFMigrationsHistory`
* `PostulacionesDbContext` → `postulaciones.__EFMigrationsHistory`
* `NotificacionesDbContext` → `notificaciones.__EFMigrationsHistory`

---

## 4.3 Procedimiento Secuencial en Local / Docker

### Paso 1 — Levantar infraestructura base

```powershell
Copy-Item .env.example .env   # editar contraseñas antes de levantar
docker compose up -d sqlserver sqlserver-init rabbitmq
docker compose ps -a
```

### Paso 2 — Inicializar base de datos y los 6 esquemas (manual si no se usó `sqlserver-init`)

```bash
docker exec -i nextalent-sqlserver /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I \
  -i /init/crear-esquemas.sql
```

### Paso 3 — Aplicar migraciones Code-First (o scripts idempotentes del Paso 4)

```powershell
dotnet tool restore

dotnet ef database update --project src/Services/Identidad/NexTalent.Identidad.Infrastructure --startup-project src/Services/Identidad/NexTalent.Identidad.Api --context IdentidadDbContext
dotnet ef database update --project src/Services/Vacantes/NexTalent.Vacantes.Infrastructure --startup-project src/Services/Vacantes/NexTalent.Vacantes.Api --context VacantesDbContext
dotnet ef database update --project src/Services/Postulaciones/NexTalent.Postulaciones.Infrastructure --startup-project src/Services/Postulaciones/NexTalent.Postulaciones.Api --context PostulacionesDbContext
dotnet ef database update --project src/Services/Notificaciones/NexTalent.Notificaciones.Infrastructure --startup-project src/Services/Notificaciones/NexTalent.Notificaciones.Api --context NotificacionesDbContext
```

### Paso 4 — Exportar y/o ejecutar scripts SQL idempotentes (`01_Produccion_Idempotente_<Servicio>.sql`)

```powershell
dotnet ef migrations script --idempotent --project src/Services/Identidad/NexTalent.Identidad.Infrastructure --startup-project src/Services/Identidad/NexTalent.Identidad.Api --context IdentidadDbContext --output Database/Scripts/01_Produccion_Idempotente_Identidad.sql
dotnet ef migrations script --idempotent --project src/Services/Vacantes/NexTalent.Vacantes.Infrastructure --startup-project src/Services/Vacantes/NexTalent.Vacantes.Api --context VacantesDbContext --output Database/Scripts/01_Produccion_Idempotente_Vacantes.sql
dotnet ef migrations script --idempotent --project src/Services/Postulaciones/NexTalent.Postulaciones.Infrastructure --startup-project src/Services/Postulaciones/NexTalent.Postulaciones.Api --context PostulacionesDbContext --output Database/Scripts/01_Produccion_Idempotente_Postulaciones.sql
dotnet ef migrations script --idempotent --project src/Services/Notificaciones/NexTalent.Notificaciones.Infrastructure --startup-project src/Services/Notificaciones/NexTalent.Notificaciones.Api --context NotificacionesDbContext --output Database/Scripts/01_Produccion_Idempotente_Notificaciones.sql
```

### Paso 5 — Aplicar objetos extra (`02_Objetos_Extra.sql`)

Crea índices RNF-01, catálogo Full-Text `ftc_NexTalent`, TVP `vacantes.FiltroHabilidadTipo`, procedimientos `sp_BuscarVacantes` y `sp_ContarFiltrosVacantes`, vistas `vw_ConteoPostulacionesEmpresa` y `vw_IndiceRespuestaEmpresa`, triggers `INSTEAD OF UPDATE, DELETE` (`THROW 51000`) y permisos `GRANT`/`DENY` por servicio:

```bash
docker cp Database/Scripts/02_Objetos_Extra.sql nextalent-sqlserver:/tmp/02_Objetos_Extra.sql
docker exec -i nextalent-sqlserver /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I -d NexTalentDb \
  -i /tmp/02_Objetos_Extra.sql
```

### Paso 6 — Ejecutar Seeders Determinísticos y levantar servicios

```powershell
docker compose up -d --build
```

---

## 4.4 Despliegue en Azure SQL Database (PaaS)

En Azure SQL Database la base `NexTalentDb` se aprovisiona desde Azure Portal / CLI (no se ejecutan `CREATE DATABASE` ni `USE`). El orden obligatorio de ejecución es:

1. **Aprovisionar servidor y base `NexTalentDb`** en Azure SQL y habilitar regla de firewall para la IP de despliegue y servicios de Azure.
2. **Crear los 6 esquemas** con `Database/Scripts/00_Crear_Esquemas_Azure.sql` conectado directamente a `-d NexTalentDb`.
3. **Aplicar los 4 scripts idempotentes** `01_Produccion_Idempotente_<Servicio>.sql` con `sqlcmd -I -N`.
4. **Aplicar `Database/Scripts/02_Objetos_Extra.sql`** **inmediatamente después de las migraciones y antes de arrancar las APIs** (en Azure SQL `EngineEdition = 5` crea usuarios contenidos `svc_*` automáticamente sin depender de `master`).
5. **Rotar contraseñas** de los usuarios `svc_*` con `ALTER USER [svc_<servicio>] WITH PASSWORD = N'<secreto-del-keyvault>'` y configurar las cadenas de conexión de cada Container App / App Service con `Encrypt=True;TrustServerCertificate=False;`.

Para ejecutar los pasos 2 a 4 en un solo comando (con verificación post-despliegue automática):

```powershell
.\Database\Scripts\Deploy-AzureSql.ps1 `
    -Server "<tu-servidor>.database.windows.net" `
    -Database "NexTalentDb" `
    -User "<admin-sql>" `
    -Password "<tu-contrasena>"
```

---

## 4.5 Verificación Post-Despliegue

1. **RNF-10 (`/health`):** `GET /health` y `/health/<servicio>` responden `200 OK` (`Healthy`).
2. **RN-02 (Salario obligatorio en motor):** `INSERT` en `vacantes.vacante` con `salario_min = 0` o `salario_max < salario_min` falla con error SQL `547`.
3. **HU-05.04 / HU-08.03 (Inmutabilidad):** `UPDATE` o `DELETE` sobre `postulaciones.historial_estado`, `vacantes.bitacora_moderacion` o `identidad.bitacora_moderacion_empresa` falla con error `51000`.
4. **RNF-01 / HU-04.02 (Búsqueda y facetas):** `EXEC vacantes.sp_BuscarVacantes` y `EXEC vacantes.sp_ContarFiltrosVacantes` ejecutan sin errores.

---

## 4.6 Gobierno de Cambios de Esquema y Estrategia de Rollback

* **Control de versiones de esquema:** Ninguna modificación a entidades, configuraciones Fluent API o scripts SQL se integra sin PR revisado por Base de Datos. Toda nueva migración debe implementar su método `Down()` completo y regenerar su archivo `01_Produccion_Idempotente_<Servicio>.sql`.
* **Rollback:** Revertir el esquema afectado mediante `dotnet ef database update <NombreMigracionAnterior>` o restaurar un punto en el tiempo (PITR en Azure SQL / `DB_NexTalent_Seeded_v1.0.bak` con `WITH REPLACE` en Docker).
