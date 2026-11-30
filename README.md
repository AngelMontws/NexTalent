# NexTalent

Bolsa de trabajo web responsiva para México. Cada vacante publica su rango salarial, cada postulación muestra su estatus en tiempo real y el candidato puede recibir alertas y postularse por WhatsApp.

Proyecto escolar del equipo **Gustambitos** · UPIICSA – IPN. El documento del proyecto es la fuente de verdad de las decisiones de producto, arquitectura y datos.

## Requisitos

- Git
- .NET SDK 10 (10.0.100 o superior de la rama 10.0). `global.json` fija esta versión: si solo tienes el SDK 11, instala también el 10.
- Docker Desktop (debe estar abierto antes de usar `docker`)
- Opcional: Node.js 20 o superior (solo para `npm run dev`), SSMS para consultar SQL Server

## Cómo empezar

```powershell
git clone https://github.com/AngelMontws/NexTalent.git
cd NexTalent
Copy-Item .env.example .env      # luego edita .env con tus propias contraseñas y claves
docker compose up -d --build     # la primera vez tarda varios minutos
docker compose ps -a
```

Nunca subas el archivo `.env` a Git: contiene contraseñas y está ignorado. El `.env.example` explica cada valor. La contraseña de SQL Server necesita al menos 8 caracteres con mayúsculas, minúsculas, números y símbolos, sin `$ " ' \ ;` ni espacios. `JWT_KEY` e `INTERNO_API_KEY` necesitan al menos 32 caracteres.

En `docker compose ps -a` debes ver:

- `rabbitmq` y `sqlserver` en `healthy`;
- `sqlserver-init` en `Exited (0)` (es de un solo uso);
- `identidad`, `vacantes`, `postulaciones`, `notificaciones`, `gateway` y `frontend` en `Up`.

**Un paso manual después de crear la base:** la búsqueda de vacantes usa el procedimiento `vacantes.sp_BuscarVacantes` y otras vistas y disparadores de `Database/Scripts/02_Objetos_Extra.sql`, que el compose no aplica. Córrelo una vez, y otra vez después de cada `docker compose down -v`. El `-I` es obligatorio:

```powershell
docker cp Database/Scripts/02_Objetos_Extra.sql nextalent-sqlserver:/tmp/02_Objetos_Extra.sql
docker exec nextalent-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "<MSSQL_SA_PASSWORD>" -C -I -b -d NexTalentDb -i /tmp/02_Objetos_Extra.sql
```

Se puede repetir sin error. **Vuelve a correrlo después de cada `git pull` que cambie ese archivo**: por ejemplo, #93 agregó `sp_ContarFiltrosVacantes` y sin él la búsqueda responde 500.

Abre **`http://localhost:5173`**. Comprobación rápida del backend (en PowerShell usa `curl.exe`):

```powershell
curl.exe -i http://localhost:5000/health
curl.exe -i "http://localhost:5000/api/vacantes?tamanoPagina=1"
```

`docker compose down` detiene todo y conserva los datos; `docker compose down -v` los borra.

### Cuentas de prueba

Las siembra cada servicio al arrancar en `Development`. Contraseña de todas: `NexTalent2026!` (se cambia con `SEED_DEFAULT_PASSWORD`).

| Correo | Rol | Notas |
|---|---|---|
| `admin@nextalent.mx` | Administrador | Verifica empresas, modera habilidades propuestas y vacantes reportadas |
| `reclutador1@empresa1.mx` | Reclutador | Laura Mendoza · Empresa de prueba 1 (verificada) |
| `reclutador2@empresa2.mx` | Reclutador | Carlos Ramírez · Empresa de prueba 2 (verificada) |
| `candidato1@nextalent.mx` | Candidato | Ana Sofía López · WhatsApp vinculado |
| `candidato2@nextalent.mx` | Candidato | Diego Martínez · WhatsApp vinculado |
| `candidato3@nextalent.mx` | Candidato | Valeria Sánchez |
| `candidato4@nextalent.mx` | Candidato | Luis Gómez · perfil incompleto, sin WhatsApp |

Desde la pantalla de inicio también se puede registrar un candidato nuevo («Busco empleo») o una empresa con su RFC («Soy empresa»). La empresa queda en revisión hasta que el administrador la aprueba.

### Correo y WhatsApp

**Correo real (SMTP).** Si el `.env` tiene `SMTP_HOST`, `SMTP_USER` y `SMTP_PASSWORD`, Notificaciones manda los correos de verdad. Eso incluye la verificación de cuenta, el bloqueo por intentos, la empresa aprobada o rechazada, la vacante por vencer, el mensaje del reclutador y el respaldo de los avisos. Con Gmail se usa una contraseña de aplicación (https://myaccount.google.com/apppasswords) y el puerto 587. Si no hay datos SMTP, los correos se simulan y se leen en «Mi cuenta» → «Correos recibidos (simulador)», solo en `Development`.

Los enlaces de los correos usan `FRONTEND_URL` (por defecto `http://localhost:5173`). Para abrirlos desde otro dispositivo, pon ahí la IP de la computadora, por ejemplo `http://192.168.1.50:5173`.

**WhatsApp (simulado).** Sin cuenta de WhatsApp Cloud API los mensajes no salen a ningún teléfono. Con `ASPNETCORE_ENVIRONMENT=Development` (el valor del compose), Notificaciones guarda cada mensaje en un **simulador**. En «Mi cuenta» del candidato se ve el código de verificación, se pueden pedir alertas de vacantes y se puede tocar el botón «Postularme» como si fuera el chat. El webhook para recibir mensajes de Meta ya valida la firma; para enviar de verdad falta el cliente de la Graph API, con número y plantillas aprobadas por Meta. El simulador no existe fuera de `Development`.

## Arquitectura

Cuatro microservicios .NET 10 con Clean Architecture (`Api`, `Application`, `Domain`, `Infrastructure`) detrás de un API Gateway YARP. Se comunican por eventos en RabbitMQ con MassTransit 8 y Transactional Outbox. Usan una sola base SQL Server con un esquema por servicio.

| Servicio | Responsable | Qué hace |
|---|---|---|
| Identidad | Backend 1 | Registro y login con JWT, bloqueo tras 5 intentos, perfil del candidato con CURP y domicilio, CV en PDF, registro y verificación de empresas |
| Vacantes y Búsqueda | Backend 1 | Publicar con salario obligatorio, búsqueda de texto completo, catálogo y propuestas de habilidades, caducidad a 30 días con aviso el día 27, renovar y cerrar, reportes de vacantes (3 reportes la ocultan) y moderación con bitácora |
| Postulaciones | Backend 2 | Postular con folio, máquina de estados, tablero del reclutador, historial, índice de respuesta de la empresa y estatus en tiempo real (SignalR) |
| Notificaciones | Backend 2 | Bandeja web, WhatsApp (vinculación, avisos de estatus, alertas con botón «Postularme»), correo de respaldo, recordatorio a 10 días hábiles y reintentos |
| Frontend | Frontend | React 18 + Vite + TypeScript + Tailwind, servido por nginx en Docker |

Tareas programadas con Hangfire, cada servicio en su propio esquema: `[HangFire]` para Notificaciones y `[HangFireVacantes]` para Vacantes. Si dos servicios comparten esquema, cada uno deshabilita las tareas del otro.

La prueba de caída de RNF-09 (ningún evento se pierde si Notificaciones o RabbitMQ se caen) está en [`docs/pruebas/rnf09-prueba-caida.md`](docs/pruebas/rnf09-prueba-caida.md), y la de carga (1000 eventos en ráfaga) en [`docs/pruebas/carga-notificaciones.md`](docs/pruebas/carga-notificaciones.md).

## Gateway y rutas

Todo el tráfico externo entra por el gateway en `http://localhost:5000`. El contenedor `frontend` (nginx) reenvía `/api`, `/hubs` y `/whatsapp` al gateway, así que el navegador ve un solo origen.

| Ruta pública | Servicio |
|---|---|
| `/health`, `/health/<servicio>` | Gateway y cada servicio |
| `/api/auth/**`, `/api/perfil/**`, `/api/empresas/**` | Identidad |
| `/api/vacantes/**`, `/api/habilidades/**` | Vacantes y Búsqueda |
| `/api/postulaciones/**`, `/hubs/estatus/**` (SignalR) | Postulaciones |
| `/api/notificaciones/**`, `/whatsapp/**` (webhook, vinculación y simulador) | Notificaciones |

El gateway valida el JWT y aplica una política por ruta: `Autenticado`, `Candidato`, `Reclutador`, `Administrador` o `CandidatoOReclutador`. Las rutas públicas son la búsqueda y el detalle de vacantes, el catálogo de habilidades, login, registro, verificación de correo y el webhook de WhatsApp. Un rol equivocado recibe 403 y una petición sin token, 401. Además, cada servicio vuelve a validar el token y sus propias reglas.

## Puertos

| Componente | Puerto | ¿Desde tu máquina? |
|---|---|---|
| Frontend (nginx en Docker o `npm run dev`) | 5173 | Sí: `http://localhost:5173` |
| API Gateway | 5000 | Sí: `http://localhost:5000` |
| Identidad, Vacantes, Postulaciones, Notificaciones | 5001 a 5004 | No (solo red interna de Docker; con `dotnet run` sí) |
| RabbitMQ (AMQP / panel web) | 5672 / 15672 | Sí |
| SQL Server | 1433 | Sí |

## Frontend

El compose ya lo levanta en `http://localhost:5173`: Vite compila la aplicación y nginx la sirve (`docker/frontend/`). Para desarrollar con recarga en caliente, apaga el contenedor y usa Vite. Ocupan el mismo puerto para que los enlaces de los avisos (`FRONTEND_URL`) sirvan igual:

```powershell
docker compose stop frontend
cd frontend
npm ci
npm run dev
```

Más detalle en [`frontend/README.md`](frontend/README.md).

## Base de datos (SQL Server)

SQL Server 2025 Developer en un contenedor con Full-Text Search (`docker/sqlserver/Dockerfile`). Usa una sola base, `NexTalentDb`, con **un esquema por servicio**: `identidad`, `vacantes`, `postulaciones` y `notificaciones`. Cada servicio aplica sus migraciones de EF Core al arrancar y solo lee y escribe su propio esquema. Entre esquemas se guardan ids sin llave foránea, y los datos que un servicio necesita de otro llegan por eventos a tablas `*_replica`.

El paquete documental de BD está en `Database/Docs/`: diagrama ER, diccionario de datos, matriz CRUD y manual de despliegue. Los scripts idempotentes de producción están en `Database/Scripts/`.

| Desde | Servidor | Cadena de conexión |
|---|---|---|
| Tu máquina (SSMS, `dotnet run`) | `127.0.0.1,1433` | `Server=127.0.0.1,1433;Database=NexTalentDb;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True` |
| Otro contenedor | `sqlserver,1433` | `Server=sqlserver,1433;Database=NexTalentDb;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True` |

En SSMS usa autenticación SQL Server y marca "Trust server certificate". **No uses `localhost` ni `(local)`**: si tienes SQL Server instalado en Windows, SSMS puede entrar a esa instancia en lugar de al contenedor. `SELECT @@VERSION` debe decir `on Linux`. Con `sqlcmd` usa siempre `-I`, porque los índices filtrados lo necesitan.

## RabbitMQ

Panel web: `http://localhost:15672`, con el usuario y la contraseña de tu `.env`. Cada consumidor tiene su cola durable; un mensaje que falla después de los reintentos termina en `<cola>_error`. MassTransit está fijo en la versión 8.x en `Directory.Packages.props`. La 9 es comercial: no la actualices.

## Correr un servicio sin su contenedor

```powershell
docker compose up -d rabbitmq sqlserver sqlserver-init
dotnet run --project src/Services/Vacantes/NexTalent.Vacantes.Api
```

El servicio usa el puerto de su `launchSettings.json` (5001 a 5004) y el entorno `Development`; Swagger queda en `/swagger` (por ejemplo, `http://localhost:5002/swagger`).

## Pruebas

```powershell
dotnet build NexTalent.sln
dotnet test --solution NexTalent.sln
```

Proyectos de prueba (xunit.v3 sobre Microsoft.Testing.Platform):

| Proyecto | Qué cubre |
|---|---|
| `tests/NexTalent.Contracts.Tests` | Forma de los eventos compartidos |
| `tests/Services/Identidad/NexTalent.Identidad.Domain.Tests` | Roles, bloqueo de login, perfil, RFC, CV y consentimiento de WhatsApp |
| `tests/Services/Vacantes/NexTalent.Vacantes.Domain.Tests` | Habilidades, permisos de publicación y vigencia de vacantes |
| `tests/Services/Postulaciones/*` | Máquina de estados, coincidencia, índice de respuesta, alertas y persistencia |
| `tests/Services/Notificaciones/NexTalent.Notificaciones.Application.Tests` | Vinculación, avisos y reintentos, webhook, alertas y persistencia |

Las pruebas de persistencia se omiten si no defines `NEXTALENT_PRUEBAS_SQL`. Para correrlas contra el SQL Server del compose (crean y borran su propia base temporal):

```powershell
$env:NEXTALENT_PRUEBAS_SQL = "Server=127.0.0.1,1433;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True;Encrypt=True"
dotnet test --solution NexTalent.sln
```

## Estructura del repositorio

| Ruta | Qué contiene | Responsable | Estado |
|---|---|---|---|
| `src/NexTalent.Contracts/` | Eventos compartidos entre servicios | Backend 1 y 2 | Listo |
| `src/Gateway/NexTalent.Gateway/` | API Gateway con YARP | Backend 1 | Listo |
| `src/Services/Identidad/` | Registro, login, perfil, CV y empresas | Backend 1 | Listo |
| `src/Services/Vacantes/` | Vacantes, habilidades, búsqueda y caducidad | Backend 1 | Listo |
| `src/Services/Postulaciones/` | Postulaciones, estados, tablero, índice y SignalR | Backend 2 | Listo |
| `src/Services/Notificaciones/` | Bandeja, WhatsApp, correo, alertas y recordatorios | Backend 2 | Listo |
| `frontend/` | React 18 + Vite + Tailwind | Frontend | Listo, conectado a todos los servicios |
| `tests/` | Pruebas xUnit | Todos | 7 proyectos |
| `Database/` | Paquete documental y scripts de BD | BD | Listo |
| `docker/` | Dockerfiles de .NET, frontend (nginx) y SQL Server | Backend 1 y 2 | Listo |
| `docker-compose.yml` | Todo el entorno local | Todos | Listo |
| `docs/backend2/`, `docs/pruebas/` | Contratos de eventos, máquina de estados y evidencias de pruebas | Backend 2 | Listo |
| `docs/semanas/` | Cierre de cada semana | Backend 1 | — |
| `tools/backlog/` | Importación del backlog a GitHub Projects | Backend 1 | Listo |

## Convenciones técnicas

- Las versiones de paquetes viven solo en `Directory.Packages.props`; los `.csproj` ponen el nombre sin versión.
- Clean Architecture por servicio: las reglas de negocio viven en `Domain` o `Application` y se prueban sin base de datos.
- Cada petición lleva un id de correlación (`X-Correlation-ID`) que aparece en los logs. Nunca registres contraseñas ni datos sensibles.
- Swagger y el simulador de WhatsApp solo se activan en `Development`.
- Los cambios de esquema de BD los revisa el encargado de BD antes de unirse.

## Limitaciones conocidas

- Cualquier reclutador autenticado puede ver el perfil y el CV de un candidato si conoce su id (el tablero solo muestra los de sus vacantes).
- **Sesión JWT sin refresh token (`Jwt__ExpiresMinutes: 480`):** aunque existe la tabla `identidad.refresh_token`, `AuthController` solo emite el JWT de acceso. En `docker-compose.yml` se fija `Jwt__ExpiresMinutes` en `480` minutos (8 horas) por defecto en lugar de los 15 minutos con refresh token de 7 días especificados en RNF-04.
- **Caducidad de vacantes con estado `"Cerrada"`:** `TrabajoCaducidadVacantes` marca las vacantes vencidas como `"Cerrada"` y publica `VacanteCerrada` (`Causa = "Caducidad"`), aunque la restricción `CK_Vacante_Estado` contempla también `"Caducada"`. `ReglasVigenciaVacante.PuedeRenovar` acepta ambos estados y `sp_BuscarVacantes` solo lista `"Publicada"`.
- WhatsApp solo se simula: falta el cliente de envío de la Graph API de Meta, con número y plantillas aprobadas. El correo sale de verdad si se configura SMTP.

## Cómo trabajamos

Ramas, commits y revisión de código están en [CONTRIBUTING.md](CONTRIBUTING.md).
