# NexTalent: manual técnico

**Versión:** entrega del 1 de diciembre de 2026 · **Equipo:** Gustambitos (UPIICSA – IPN)
**Estado verificado:** 29/11/2026, con `main` en el #99 y 491 pruebas automatizadas en verde.

Este manual explica cómo está construido NexTalent, cómo se levanta, cómo se prueba y qué quedó fuera del alcance. Para arrancar rápido basta con el [README](../README.md); aquí está el detalle.

---

## 1. Qué es NexTalent

Bolsa de trabajo web para México con tres reglas de producto:

- **RN-02.** Toda vacante publica su rango salarial; sin salario no se publica.
- **RN-03.** El porcentaje de coincidencia cuenta solo las habilidades **requeridas** que el candidato cumple con el nivel pedido.
- **RN-04.** Respuesta garantizada: ninguna postulación se queda sin respuesta. Hay recordatorio al reclutador a los 10 días hábiles, aviso de caducidad el día 27, cierre automático a los 30 días, y al cerrar, todo lo pendiente pasa a «No seleccionado» con aviso al candidato.

Roles: **candidato**, **reclutador** (pertenece a una empresa verificada) y **administrador**.

---

## 2. Arquitectura

```
                         Navegador (React)
                               │  http://<host>:5173
                     ┌─────────▼──────────┐
                     │  frontend (nginx)  │  SPA + reenvío de /api, /hubs, /whatsapp
                     └─────────┬──────────┘
                     ┌─────────▼──────────┐
                     │  gateway (YARP)    │  :5000 · valida JWT y política por ruta (RBAC)
                     └──┬──────┬──────┬───┴───────┐
            ┌───────────▼┐ ┌───▼────┐ ┌▼──────────┐ ┌▼───────────────┐
            │ Identidad  │ │Vacantes│ │Postulacio-│ │ Notificaciones │
            │   :5001    │ │ :5002  │ │nes :5003  │ │     :5004      │
            └─────┬──────┘ └───┬────┘ └────┬──────┘ └──────┬─────────┘
                  │  eventos (MassTransit + Outbox)        │
                  └──────────► RabbitMQ ◄──────────────────┘
                  │            │           │               │
            ┌─────▼────────────▼───────────▼───────────────▼─────┐
            │ SQL Server 2025 · base NexTalentDb                  │
            │ esquemas: identidad · vacantes · postulaciones ·    │
            │ notificaciones · HangFire · HangFireVacantes        │
            └─────────────────────────────────────────────────────┘
```

- **Un esquema por servicio.** Ningún servicio lee tablas de otro. Lo que necesita de otro servicio le llega por eventos a tablas `*_replica` (por ejemplo `postulaciones.vacante_replica` y `notificaciones.contacto_replica`).
- **Clean Architecture por servicio.** Cada uno tiene `Api` (controladores), `Application` (casos de uso), `Domain` (reglas puras, probadas sin base de datos) e `Infrastructure` (EF Core, Dapper, MassTransit, Hangfire, SMTP).
- **Comunicación síncrona mínima.** Solo Notificaciones llama a Postulaciones por HTTP interno (`/interno/postulaciones/**`, con `INTERNO_API_KEY`), para postular desde WhatsApp y sugerir vacantes en las alertas.

### Tecnologías

| Capa | Tecnología |
|---|---|
| Backend | .NET 10, ASP.NET Core, EF Core 10 (Code First), Dapper para la búsqueda |
| Mensajería | RabbitMQ 3 + **MassTransit 8.x** (versión fija; la 9 es comercial) con Transactional Outbox e Inbox en SQL Server |
| Tareas programadas | Hangfire con almacenamiento en SQL Server, un esquema por servicio |
| Tiempo real | SignalR (`/hubs/estatus`) |
| Gateway | YARP con autenticación JWT y políticas por ruta |
| Base de datos | SQL Server 2025 Developer con Full-Text Search (imagen propia) |
| Frontend | React 18, Vite, TypeScript, Tailwind CSS; nginx sin root en Docker |
| Pruebas | xunit.v3 sobre Microsoft.Testing.Platform; Playwright para recorridos en navegador |
| Contenedores | Docker Compose; los servicios corren como usuario no root (`APP_UID`) |

---

## 3. Servicios

### 3.1 Identidad (Backend 1)

| Área | Endpoints (por el gateway) | Historias |
|---|---|---|
| Cuenta | `POST /api/auth/registro`, `POST /api/auth/login`, `GET /api/auth/verificar?token=`, `POST /api/auth/verificar/reenviar` | HU-01.01, HU-01.03 |
| Perfil | `GET/PUT /api/perfil/me` (candidato), `GET /api/perfil/{id}` (reclutador) | HU-02.01, HU-02.03 c1 |
| CV | `PUT/DELETE/GET /api/perfil/me/cv`, `GET /api/perfil/{id}/cv` | HU-02.02 c4 |
| Empresas | `POST /api/empresas/registro` (anónimo), `GET /api/empresas/mia`, `GET/POST /api/empresas/mia/reclutadores/**`, `GET /api/empresas?estado=` y `POST /api/empresas/{id}/aprobar\|rechazar` (admin) | HU-01.02, HU-08.01 |

- **Contraseñas:** PBKDF2-SHA256 con 100 000 iteraciones. Mínimo 8 caracteres, con mayúscula, minúscula y número.
- **Bloqueo:** 5 intentos fallidos bloquean la cuenta 15 minutos y se publica `CuentaBloqueada`, que Notificaciones convierte en correo.
- **JWT:** claims `sub`, `role`, `email`, `empresa_id` y `reclutador_aprobado`. Duración `JWT_EXPIRES_MINUTES` (480 por defecto).
- **Verificación de correo:** token de 24 h guardado como hash SHA-256; se publica `VerificacionCorreoSolicitada`.
- **Empresas:**
  - El RFC se valida con formato y fecha.
  - Si el RFC ya existe, el nuevo reclutador entra pendiente y lo aprueba un reclutador ya aprobado de la misma empresa.
  - El admin aprueba o rechaza con un motivo de 5 a 500 caracteres; queda en la bitácora y se publica `EmpresaVerificada`.
- **CV:** solo PDF (se revisa la firma `%PDF-`), de hasta 2 MB, en el volumen `identidad-archivos`.
- **Datos sensibles:** CURP (única) y domicilio, solo para el propio candidato.

### 3.2 Vacantes y Búsqueda (Backend 1)

| Área | Endpoints | Historias |
|---|---|---|
| Publicar | `POST /api/vacantes` (reclutador aprobado de empresa verificada) | HU-03.01, HU-03.02 |
| Buscar | `GET /api/vacantes?texto=&...` (público): `sp_BuscarVacantes` con Full-Text y conteos por filtro (`sp_ContarFiltrosVacantes`) | HU-04.01, HU-04.02 |
| Detalle | `GET /api/vacantes/{id}` (público) | HU-04.03 |
| Vigencia | `POST /api/vacantes/{id}/renovar` (+30 días) y `POST /api/vacantes/{id}/cerrar` | HU-03.03 |
| Habilidades | `GET /api/habilidades`, `POST /api/habilidades/propuestas`, `GET /api/habilidades/propuestas/mias`, `GET /api/habilidades/pendientes`, `POST /api/habilidades/{id}/aprobar\|rechazar`, `GET /api/habilidades/bitacora` | HU-02.01 c4, HU-08.03 |
| Reportes y moderación | `POST /api/vacantes/{id}/reportes`, `GET /api/vacantes/moderacion`, `POST /api/vacantes/moderacion/{id}/aprobar\|rechazar` | HU-08.02, HU-08.03 |

- **Tarea `vacantes-caducidad-diaria`** (Hangfire, esquema `[HangFireVacantes]`, cola `vacantes`, todos los días a las 06:00 UTC):
  - el día 27 publica `VacantePorVencer`;
  - el día 30 cierra la vacante y publica `VacanteCerrada` con causa `Caducidad`.
- **Reportes:** con 3 reportes de personas distintas la vacante pasa a `OcultaPorReportes` y deja de aparecer en la búsqueda.
- **Moderación:** el admin la vuelve a publicar o la cierra (`VacanteCerrada` con causa `Moderacion`, más `VacanteModerada`). Cada decisión queda en `vacantes.bitacora_moderacion`.
- **Índice de respuesta:** consume `IndiceRespuestaActualizado` y guarda el porcentaje en el resumen de la empresa, que se muestra en las tarjetas.

### 3.3 Postulaciones (Backend 2)

| Área | Endpoints | Historias |
|---|---|---|
| Candidato | `POST /api/postulaciones`, `GET /api/postulaciones/mias`, `GET /api/postulaciones/{id}` | HU-05.01, HU-05.02, HU-05.04 |
| Reclutador | `GET /api/postulaciones/vacantes/{id}/candidatos`, `POST /api/postulaciones/{id}/abrir-perfil`, `PATCH /api/postulaciones/{id}/estado` | HU-06.01, HU-06.02, HU-06.03 |
| Interno | `POST /interno/postulaciones`, `POST /interno/postulaciones/sugerencias`, `POST /interno/postulaciones/{id}/recordatorio-enviado` (solo red interna, con API key) | HU-07.02, HU-07.03 |
| Tiempo real | SignalR `/hubs/estatus` | HU-05.02 |

- **Folio:** `NT-000001`, consecutivo.
- **Máquina de estados** (detalle en [`backend2/maquina-estados.md`](backend2/maquina-estados.md)): Enviada → Vista → EnRevision → Entrevista → OfertaContratado, con «No seleccionado» posible desde cualquier etapa.
  - Reactivar desde «No seleccionado» exige motivo.
  - El mensaje opcional al candidato le llega por correo.
- **Historial inmutable** (HU-05.04 c2): guarda el estado anterior, el nuevo, quién lo cambió, la fecha y la causa. No se puede editar ni borrar; `02_Objetos_Extra.sql` agrega un trigger y un `DENY`.
- **Coincidencia (RN-03):**
  - se calcula al postular con la instantánea de habilidades del perfil;
  - las deseables no cuentan;
  - el tablero ordena por coincidencia y se puede filtrar por habilidad, coincidencia y salario esperado.
- **Índice de respuesta de la empresa:**
  - se recalcula con cada `PostulacionCreada` o `EstatusCambiado`, con la misma regla que la vista `postulaciones.vw_IndiceRespuestaEmpresa`;
  - el resultado se publica como `IndiceRespuestaActualizado`.
- **Al cerrarse una vacante** (`VacanteCerrada`): todas sus postulaciones pendientes pasan a «No seleccionado» con causa `VacanteCerrada` (RN-04).

### 3.4 Notificaciones (Backend 2)

| Área | Endpoints | Historias |
|---|---|---|
| Bandeja web | `GET /api/notificaciones`, `PATCH /api/notificaciones/{id}/leida`, `POST /api/notificaciones/leidas` | NT-041 |
| WhatsApp | `POST /whatsapp/vincular`, `POST /whatsapp/verificar`, `GET /whatsapp/vinculacion`, `PUT /whatsapp/alertas` | HU-07.01, HU-07.02 |
| Webhook de Meta | `GET/POST /whatsapp/webhook` (público, valida la firma `X-Hub-Signature-256` con `WHATSAPP_APP_SECRET`) | HU-07.03, BAJA |
| Simulador (solo Development) | `GET /whatsapp/simulador`, `GET /whatsapp/simulador/correos`, `POST /whatsapp/simulador/alertas`, `POST /whatsapp/simulador/boton` | Demo |

**Qué avisa y por dónde:**

| Evento | Aviso |
|---|---|
| `PostulacionCreada` | Al reclutador: bandeja web y WhatsApp, sin datos personales del candidato (NT-041, NT-044) |
| `EstatusCambiado` | Al candidato: WhatsApp P-02 en cada cambio de etapa. Hasta 3 reintentos con espera creciente y luego correo de respaldo. Si es «No seleccionado», incluye un enlace a vacantes similares (HU-07.04, HU-05.03 c4) |
| `VacantePorVencer` | Al reclutador: bandeja y correo 3 días antes de caducar (HU-03.03) |
| `VacanteModerada` | Al reclutador: bandeja y correo con el motivo (HU-08.03) |
| `EmpresaVerificada` | A los reclutadores de la empresa: correo de aprobación o rechazo (HU-08.01) |
| `CuentaBloqueada` | Al usuario: correo (HU-01.03) |
| `VerificacionCorreoSolicitada` | Al usuario: correo con el enlace `/verificar-correo?token=` (HU-01.01 c3) |
| `VacanteCerrada` | Cierra los seguimientos pendientes del recordatorio de 10 días |

**Tareas Hangfire** (esquema `[HangFire]`):

| Tarea | Cuándo | Qué hace |
|---|---|---|
| `reintentar-notificaciones` | Cada minuto | Reintenta los WhatsApp fallidos y, al tercer fallo, manda correo |
| `recordatorio-10-dias-habiles` | Diario, 14:00 UTC | Avisa al reclutador de postulaciones sin respuesta en 10 días hábiles (RN-04) |
| `alertas-vacantes-whatsapp` | Diario, 15:00 UTC (9:00 en México) | Alerta P-01 con hasta 3 vacantes compatibles y botón «Postularme», según la frecuencia elegida (diaria o semanal) |

**Correo:**
- Con `SMTP_HOST`, `SMTP_USER` y `SMTP_PASSWORD` sale por SMTP real (STARTTLS, puerto 587; probado con Gmail y contraseña de aplicación).
- Sin esos datos se usa `SimuladorCorreo`.
- Los dominios de las cuentas sembradas (`nextalent.mx`, `empresa1.mx`, `ejemplo.com`…) siempre van al simulador, para que no reboten.

**WhatsApp:** el envío está **simulado** (`SimuladorWhatsapp`). La recepción por webhook ya funciona con Meta; falta el cliente de envío de la Graph API (ver §11).

### 3.5 Gateway (Backend 1)

YARP en el puerto 5000. Valida el JWT y aplica una política por ruta: `Autenticado`, `Candidato`, `Reclutador`, `Administrador` o `CandidatoOReclutador`.

- **Rutas públicas:** búsqueda y detalle de vacantes, catálogo de habilidades, login, registro, verificación de correo, registro de empresa y webhook de WhatsApp.
- **Sin token:** 401. **Rol equivocado:** 403.
- **SignalR:** acepta el token como `access_token` en la URL.
- Cada servicio vuelve a validar el token y sus propias reglas.

El 29/11/2026 se revisaron 45 llamadas del frontend con los tres roles y sin sesión, todas con la respuesta esperada.

### 3.6 Frontend

- **Pantallas:** una por opción del menú de cada rol. Detalle en [`frontend/README.md`](../frontend/README.md).
- **Organización:**
  - un módulo por servicio en `frontend/src/api/`;
  - estado compartido en `ContextoAplicacion.tsx`;
  - la sesión se guarda en `sessionStorage`.
- **Búsqueda:**
  - el texto lo resuelve el servidor con Full-Text, en título y descripción y sin importar acentos;
  - los filtros y sus conteos se calculan en pantalla sobre las vacantes publicadas.
- **Diseño:** responsivo de 360 px a escritorio, con barra inferior en móvil y modo oscuro.

---

## 4. Mensajería

| Evento | Publica | Consumen |
|---|---|---|
| `ContactoActualizado` | Identidad | Notificaciones |
| `PerfilHabilidadesActualizado` | Identidad | Postulaciones |
| `EmpresaVerificada` | Identidad | Vacantes, Notificaciones |
| `CuentaBloqueada` | Identidad | Notificaciones |
| `VerificacionCorreoSolicitada` | Identidad | Notificaciones |
| `VacantePublicada` | Vacantes | Postulaciones |
| `VacanteCerrada` | Vacantes | Postulaciones, Notificaciones |
| `VacantePorVencer` | Vacantes | Notificaciones |
| `VacanteModerada` | Vacantes | Notificaciones |
| `PostulacionCreada` | Postulaciones | Notificaciones, Postulaciones (índice y tiempo real) |
| `EstatusCambiado` | Postulaciones | Notificaciones, Postulaciones (índice y tiempo real) |
| `IndiceRespuestaActualizado` | Postulaciones | Vacantes |
| `ConsentimientoWhatsappCambiado` | Notificaciones | Identidad |

Los contratos viven en `src/NexTalent.Contracts/`. Cada evento lleva `EventoId` y `OcurridoEn`; los que pueden llegar desordenados llevan además `Version` o `VersionEvento`.

**Garantías (RNF-09):**

1. **Outbox transaccional.** El evento se guarda en `<esquema>.OutboxMessage` en la misma transacción que el cambio de negocio. Si RabbitMQ está caído, la operación igual se guarda y el evento sale cuando vuelve.
2. **Colas durables.** Si un consumidor está apagado, sus mensajes esperan en RabbitMQ.
3. **Inbox e idempotencia.** Cada consumidor revisa `EventoId` (o `Version`) y no repite efectos si el mensaje llega dos veces.
4. **Reintentos.** `UseMessageRetry` con 100 ms, 500 ms, 1 s y 5 s. Lo que falla después de eso queda en `<cola>_error`.

Prueba de caída con evidencia: [`pruebas/rnf09-prueba-caida.md`](pruebas/rnf09-prueba-caida.md).

---

## 5. Datos

- **Base:** `NexTalentDb` en SQL Server 2025.
- **Paquete documental de BD:** `Database/Docs/` (diagrama ER, diccionario de datos, matriz CRUD y seguridad, manual de despliegue Code First).
- **Migraciones:** EF Core por servicio. Cada servicio las aplica al arrancar y siembra los datos de prueba en `Development`.
- **Scripts de producción:** `Database/Scripts/00_Crear_Esquemas.sql` y `01_Produccion_Idempotente_<Servicio>.sql`, idempotentes.
- **`02_Objetos_Extra.sql`:** procedimientos (`sp_BuscarVacantes`, `sp_ContarFiltrosVacantes`), vistas (`vw_IndiceRespuestaEmpresa`), triggers de inmutabilidad y permisos.
  - **No lo aplica Docker Compose.** Hay que correrlo a mano con `sqlcmd -I` después de crear la base y cada vez que cambie (ver README).
  - Sin él, la búsqueda responde 500.
- **Esquemas de Hangfire separados** (`[HangFire]` y `[HangFireVacantes]`). Compartirlos hacía que cada servidor deshabilitara las tareas del otro (corregido en #85 y #92).
- **Datos sensibles:**
  - CURP y domicilio solo en `identidad`;
  - los CV en un volumen, no en la base;
  - los tokens de verificación solo como hash;
  - los códigos de WhatsApp como HMAC.

---

## 6. Seguridad

| Tema | Cómo se resuelve |
|---|---|
| Autenticación | JWT HS256 firmado con `JWT_KEY` (mínimo 32 caracteres), validado en el gateway y en cada servicio |
| Autorización | Políticas RBAC por ruta en el gateway, más reglas de propiedad en cada servicio (un reclutador solo mueve postulaciones de su empresa) |
| Fuerza bruta | Bloqueo de 15 min tras 5 intentos y aviso por correo |
| Contraseñas | PBKDF2-SHA256 con 100 000 iteraciones; nunca se registran en logs |
| Correo | Verificación con token de un solo uso (24 h) guardado como hash; el reenvío responde igual exista o no la cuenta |
| Archivos | CV solo PDF con firma comprobada y hasta 2 MB |
| WhatsApp | Consentimiento explícito con fecha; BAJA en cualquier momento; firma del webhook validada |
| Secretos | Solo en `.env` (ignorado por Git); `.env.example` documenta cada valor |
| Contenedores | Servicios y nginx sin root |
| Trazabilidad | `X-Correlation-ID` en cada petición y en los logs; bitácoras inmutables de moderación, verificación e historial de postulaciones |

---

## 7. Configuración (`.env`)

| Variable | Uso | Obligatoria |
|---|---|---|
| `MSSQL_SA_PASSWORD` | Contraseña de SQL Server (8+ caracteres, sin `$ " ' \ ;` ni espacios) | Sí |
| `RABBITMQ_USER`, `RABBITMQ_PASSWORD` | Credenciales de RabbitMQ | Sí |
| `JWT_ISSUER`, `JWT_AUDIENCE`, `JWT_KEY` | Firma del token; la clave debe tener 32 caracteres o más | Sí |
| `JWT_EXPIRES_MINUTES` | Duración de la sesión (480 por defecto) | No |
| `INTERNO_API_KEY` | Llamadas internas de Notificaciones a Postulaciones (32 caracteres o más) | Sí |
| `SEED_DEFAULT_PASSWORD` | Contraseña de las cuentas sembradas (`NexTalent2026!` por defecto) | No |
| `FRONTEND_URL` | Base de los enlaces en correos y WhatsApp (por defecto `http://localhost:5173`) | No |
| `FRONTEND_PORT` | Puerto publicado del frontend (5173) | No |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` | Correo real; vacío = simulador | No |
| `WHATSAPP_VERIFY_TOKEN`, `WHATSAPP_APP_SECRET` | Webhook de Meta; vacío = el webhook responde 503 | No |
| `VITE_SIMULADOR_WHATSAPP` | Muestra el simulador en la imagen del frontend (`true` en el compose) | No |

---

## 8. Despliegue

### 8.1 Local

Ver [README → Cómo empezar](../README.md#cómo-empezar). En resumen:

1. Copiar `.env.example` a `.env` y llenar los valores.
2. `docker compose up -d --build`.
3. Aplicar `02_Objetos_Extra.sql`.
4. Abrir `http://localhost:5173`.

### 8.2 Ramas y Azure

| Rama | Para qué |
|---|---|
| `develop` | Integración: todos los PR van aquí |
| `main` | Lo que se despliega en Azure; solo recibe PR desde `develop` cuando está probado |
| `deploy/azure` | Archivos y ajustes propios del despliegue en Azure |

Al pasar a Azure hay que:

- poner `FRONTEND_URL` con la dirección pública, para que los enlaces de los correos funcionen fuera de la computadora;
- configurar `SMTP_*`;
- definir en qué paso se aplica `02_Objetos_Extra.sql`;
- si la base pasa a Azure SQL Database, revisar Full-Text Search, los índices filtrados y los esquemas de Hangfire.

---

## 9. Pruebas

| Tipo | Dónde | Cómo se corre |
|---|---|---|
| Unitarias de dominio y aplicación | `tests/**` (7 proyectos) | `dotnet test --solution NexTalent.sln` |
| Persistencia contra SQL Server real | `PersistenciaNotificacionesTests`, `PersistenciaTests` de Postulaciones | Definir `NEXTALENT_PRUEBAS_SQL`; crean y borran su propia base temporal |
| Recorridos en navegador | Scripts de Playwright con Chrome (uso del equipo) | Por historia: registro, verificación, postulación, tablero, moderación, etc. |
| Caída controlada (RNF-09) | [`pruebas/rnf09-prueba-caida.md`](pruebas/rnf09-prueba-caida.md) | Pasos y script `pruebas/rnf09.mjs` |
| Carga de notificaciones | [`pruebas/carga-notificaciones.md`](pruebas/carga-notificaciones.md) | `node docs/pruebas/carga-notificaciones.mjs 1000 25`: 1000/1000 avisos, 58–73 por segundo |
| Accesibilidad y Lighthouse móvil (RNF-07, RNF-08) | [`pruebas/accesibilidad-y-rendimiento.md`](pruebas/accesibilidad-y-rendimiento.md) | Scripts `pruebas/auditoria-axe.mjs` y `pruebas/auditoria-lighthouse.mjs` |
| Permisos del gateway | 45 llamadas por rol (29/11/2026) | Ver §3.5 |

Al 29/11/2026 hay 491 pruebas: 472 pasan y 19 se omiten sin `NEXTALENT_PRUEBAS_SQL`. Con SQL Server real pasan todas.

---

## 10. Operación

| Necesito… | Cómo |
|---|---|
| Ver el estado | `docker compose ps -a` |
| Ver errores de un servicio | `docker logs nextalent-<servicio> 2>&1 \| grep -iE "fail\|exception"` |
| Revisar colas y mensajes con error | Panel de RabbitMQ en `http://localhost:15672`; las colas `*_error` deben estar vacías |
| Ver o forzar tareas programadas | Tablas `[HangFire].*` y `[HangFireVacantes].*`. Para correr una tarea ya: poner en el pasado `CreatedAt` y `NextExecution` del `Hash` `recurring-job:<id>` y el `Score` del `Set` `recurring-jobs` |
| La búsqueda responde 500 | Volver a aplicar `02_Objetos_Extra.sql` |
| Leer un código de WhatsApp o un correo en la demo | «Mi cuenta» → simulador (solo `Development`) |
| Reiniciar los datos | `docker compose down -v` y luego `up -d --build`, y aplicar otra vez `02_Objetos_Extra.sql` |

---

## 11. Estado por historia

✅ completa · 🟡 parcial · ❌ fuera de alcance. Verificado contra el código el 29/11/2026.

| Historia | Prioridad | Estado | Nota |
|---|---|---|---|
| HU-01.01 Registro de candidato | Must | ✅ | Incluye verificación de correo de 24 h |
| HU-01.02 Registro de reclutador y empresa | Must | ✅ | RFC; un reclutador aprobado acepta a los nuevos |
| HU-01.03 Inicio de sesión por rol | Must | ✅ | Bloqueo de 15 min y RBAC en el gateway |
| HU-01.04 Recuperación de contraseña | Should | ❌ | Sin implementar |
| HU-02.01 Habilidades del catálogo | Must | ✅ | Con propuestas y moderación |
| HU-02.02 Experiencia y formación | Should | 🟡 | Solo c4 (CV en PDF de hasta 2 MB); las tablas existen sin endpoints |
| HU-02.03 Preferencias de salario y modalidad | Should | 🟡 | c1 (salario esperado, que usa el filtro del reclutador); faltan c2–c4 |
| HU-02.04 Indicador de perfil completo | Could | 🟡 | El servidor recalcula `completitud_pct`; no hay barra en pantalla |
| HU-03.01 Vacante con rango salarial | Must | ✅ | |
| HU-03.02 Habilidades requeridas y deseables | Must | ✅ | |
| HU-03.03 Caducidad y renovación | Must | ✅ | Aviso el día 27, cierre el 30, renovar y cerrar |
| HU-03.04 Borradores y vista previa | Should | 🟡 | Hay vista previa y borrador en el navegador; no hay borradores en el servidor |
| HU-04.01 Búsqueda por palabra clave | Must | 🟡 | c1–c3 sí; c4: se cargan hasta 50 de una vez, sin paginación de 20 |
| HU-04.02 Filtros con conteo | Must | 🟡 | c1 y c4 sí; en móvil los filtros van en una ventana (c2); la URL no guarda los filtros (c3) |
| HU-04.03 Tarjeta de vacante | Must | ✅ | |
| HU-04.04 Porcentaje de coincidencia | Should | 🟡 | c1 y c2 sí; se ordena por coincidencia solo en «vacantes similares»; la búsqueda pide sesión (c4 no aplica) |
| HU-05.01 Postulación en un clic | Must | ✅ | Con CV opcional y vacantes similares si cerró |
| HU-05.02 Mis postulaciones | Must | ✅ | Tiempo real con SignalR |
| HU-05.03 Respuesta garantizada | Must | ✅ | Recordatorio de 10 días hábiles y cierre con «No seleccionado» |
| HU-05.04 Historial de estados | Should | ✅ | Inmutable |
| HU-06.01 Candidatos por coincidencia | Must | ✅ | Filtros por habilidad, coincidencia y salario |
| HU-06.02 Tablero Kanban | Must | ✅ | Motivo al descartar y al reactivar |
| HU-06.03 Acciones masivas | Should | ✅ | Con mensaje opcional al candidato |
| HU-06.04 Métricas de la vacante | Could | ❌ | Solo existe el índice de respuesta por empresa |
| HU-07.01 Vincular WhatsApp | Must | ✅ | Envío simulado |
| HU-07.02 Alertas por WhatsApp | Should | ✅ | Envío simulado |
| HU-07.03 Postularse desde WhatsApp | Must | ✅ | Webhook real y simulador |
| HU-07.04 Avisos de estatus | Must | ✅ | Reintentos y respaldo por correo real |
| HU-08.01 Verificación de empresas | Must | ✅ | |
| HU-08.02 Reporte de vacante | Should | ✅ | 3 reportes la ocultan |
| HU-08.03 Moderación con bitácora | Should | ✅ | Habilidades y vacantes |
| HU-08.04 Tablero de salud | Could | ❌ | Sin implementar |

| No funcional | Estado | Nota |
|---|---|---|
| RNF-04 Sesión con refresh token | 🟡 | Token de acceso de 8 h; la tabla `refresh_token` existe pero no se usa |
| RNF-07 Accesibilidad WCAG 2.1 AA | ✅ | axe: 0 fallos en 13 pantallas, 360 y 1280 px, modo claro y oscuro; Lighthouse accesibilidad 100 |
| RNF-08 Lighthouse ≥ 90 en móvil | ✅ | 91–99 en las 4 pantallas de entrada (mediana de 3 corridas); faltan las rondas con usuarios y el SUS (UX) |
| RNF-09 Sin pérdida de eventos | ✅ | Outbox, colas durables, inbox, prueba de caída y prueba de carga de 1000 eventos |

---

## 12. Limitaciones conocidas y trabajo futuro

1. **Envío real de WhatsApp.** Falta un cliente de la Graph API de Meta que implemente `IWhatsapp`, con número verificado y plantillas aprobadas para P-01 y P-02. El webhook de entrada ya funciona.
2. **Refresh token (RNF-04).** Emitir, rotar y revocar usando `identidad.refresh_token` y bajar el token de acceso a 15 minutos.
3. **Recuperar contraseña (HU-01.04).** Reutilizar el patrón de token con hash de la verificación de correo, con vigencia de 30 min.
4. **Búsqueda.** Paginación de 20 en 20 con scroll (HU-04.01 c4), filtros en la URL (HU-04.02 c3) y ordenar por coincidencia (HU-04.04 c3).
5. **Perfil.**
   - Experiencia y formación (HU-02.02).
   - Preferencias de modalidad y ubicación aplicadas a la búsqueda (HU-02.03).
   - Barra de perfil completo (HU-02.04).
6. **Métricas.** Métricas por vacante y tablero de salud con CSV (HU-06.04, HU-08.04).
7. **Privacidad del CV.** Hoy un reclutador autenticado puede abrir el perfil o el CV de cualquier candidato si conoce su id. Debería limitarse a quienes se postularon a sus vacantes.
8. **`02_Objetos_Extra.sql`.**
   - Automatizar su aplicación en el despliegue.
   - Quitar las definiciones duplicadas de `sp_BuscarVacantes` y `sp_ContarFiltrosVacantes`.
9. **Correo y WhatsApp simulados.** La bandeja del simulador vive en memoria y se pierde al reiniciar Notificaciones; el registro de cada envío sí queda en `notificaciones.notificacion`.
