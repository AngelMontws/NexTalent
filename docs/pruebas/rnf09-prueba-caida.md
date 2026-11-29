# RNF-09: prueba de caída controlada

**Fecha:** 29/11/2026 · **Entorno:** `docker compose` local · **Responsable:** Backend 2
**Requisito:** ningún evento se pierde si Notificaciones o RabbitMQ se caen (RNF-09, HU-07.04 c4).

**Resultado: APROBADA.** En los dos escenarios todos los eventos llegaron después de la caída, sin duplicados y sin mensajes en colas de error.

## Cómo lo garantiza el sistema

| Pieza | Qué hace |
|---|---|
| Colas durables de RabbitMQ | Si Notificaciones está apagado, los eventos se quedan en su cola (`PostulacionCreadaConsumidor`, `EstatusCambiadoConsumidor`…) hasta que vuelve. |
| Transactional Outbox de MassTransit (EF Core) | Postulaciones guarda el evento en `postulaciones.OutboxMessage` **en la misma transacción** que el cambio de estado. Si RabbitMQ no está, el cambio se guarda igual y el evento sale cuando el broker regresa. |
| Inbox de MassTransit en Notificaciones | Si un mensaje se entrega dos veces, se procesa una sola vez. |
| Reintentos (`UseMessageRetry` 100 ms, 500 ms, 1 s, 5 s) | Errores pasajeros, como una carrera entre consumidores, se resuelven solos. |
| Tarea `reintentar-notificaciones` (Hangfire, cada minuto) | Reintenta los envíos de WhatsApp fallidos (hasta 3, con espera creciente) y luego avisa por correo (HU-07.04). |

## Escenario A: Notificaciones apagado

| Paso | Acción | Resultado esperado | Resultado obtenido |
|---|---|---|---|
| 1 | `docker stop nextalent-notificaciones` | Las colas se quedan sin consumidor | `consumers = 0` ✅ |
| 2 | candidato1 se postula a «Analista de Datos Jr.» | La API responde aunque Notificaciones esté apagado | `201`, folio NT-000011 ✅ |
| 3 | El reclutador abre el perfil (Enviada → Vista) y la pasa a EnRevision | Los eventos esperan en RabbitMQ | `EstatusCambiadoConsumidor = 2`, `PostulacionCreadaConsumidor = 1` ✅ |
| 4 | `docker start nextalent-notificaciones` | Se consumen los 3 eventos | Colas en 0 con 1 consumidor ✅ |
| 5 | Consultar `notificaciones.notificacion` de NT-000011 | Aviso web y WhatsApp al reclutador, P-02 de Vista y EnRevision al candidato | 4 avisos `Enviada` ✅ |

## Escenario B: RabbitMQ apagado

| Paso | Acción | Resultado esperado | Resultado obtenido |
|---|---|---|---|
| 1 | `docker stop nextalent-rabbitmq` | — | — |
| 2 | El reclutador pasa NT-000011 a Entrevista | La API responde y el cambio se guarda | `200`, `estado_actual = Entrevista` ✅ |
| 3 | Consultar `postulaciones.OutboxMessage` | El evento queda en el outbox | 1 mensaje ✅ |
| 4 | `docker start nextalent-rabbitmq` | El outbox se vacía y llega el aviso | Outbox en 0; P-02 de Entrevista `Enviada` unos 21 s después ✅ |
| 5 | Revisar colas `_error` y `_skipped` | Vacías | Ninguna ✅ |

La salida completa de los comandos está en [`rnf09-evidencia-2026-11-29.txt`](rnf09-evidencia-2026-11-29.txt).

## Cómo repetirla

Con todo levantado (`docker compose up -d`) y `MSSQL_SA_PASSWORD` en `.env`:

```bash
# Escenario A
docker stop nextalent-notificaciones
node docs/pruebas/rnf09.mjs postular              # anota el ID que imprime
node docs/pruebas/rnf09.mjs abrir <ID>
node docs/pruebas/rnf09.mjs mover <ID> EnRevision
docker exec nextalent-rabbitmq rabbitmqctl list_queues name messages consumers   # mensajes > 0
docker start nextalent-notificaciones
# Consultar: SELECT canal, plantilla, estado_envio FROM notificaciones.notificacion WHERE referencia_folio = '<folio>'

# Escenario B
docker stop nextalent-rabbitmq
node docs/pruebas/rnf09.mjs mover <ID> Entrevista  # responde 200
# Consultar: SELECT COUNT(*) FROM postulaciones.OutboxMessage   → 1
docker start nextalent-rabbitmq
# Unos 20 s después: el outbox queda en 0 y aparece el aviso P-02:Entrevista
```

`rnf09.mjs postular` usa candidato1 y la vacante «Analista de Datos Jr.». Si candidato1 ya se postuló a esa vacante, cambia la búsqueda en el script o usa otra cuenta.

## Hallazgo relacionado

Durante la prueba de HU-03.03 se encontró que Vacantes y Notificaciones compartían el esquema `[HangFire]`. Cada servidor deshabilitaba las tareas del otro, incluida `reintentar-notificaciones`, que esta prueba necesita. Se corrigió en el #85: Vacantes usa `[HangFireVacantes]`.
