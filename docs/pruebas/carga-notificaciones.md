# Prueba de carga de Notificaciones

**Fecha:** 29/11/2026 · **Entorno:** `docker compose` local (Windows 11, Docker Desktop) · **Responsable:** Backend 2
**Origen:** fase 5 de Backend 2, «Pruebas de carga de notificaciones» (Documentación v5, §4.3). Complementa RNF-09 (`rnf09-prueba-caida.md`) y HU-07.04.

**Resultado: APROBADA.** En dos corridas de 1000 eventos `EstatusCambiado` lanzados en ráfaga, el 100 % recibió su aviso:
- Sin pendientes, sin fallos y sin avisos duplicados.
- 0 advertencias o errores en el log.
- Rendimiento de 58 a 73 avisos por segundo.

## Qué se prueba

El script `carga-notificaciones.mjs` manda N eventos `EstatusCambiado` **directo a la cola de Notificaciones** (`EstatusCambiadoConsumidor`) por la API de administración de RabbitMQ. Usa el mismo formato de sobre que publica MassTransit desde Postulaciones. Después consulta `notificaciones.notificacion` cada segundo hasta que todos los avisos quedan enviados.

- **Camino completo de HU-07.04 c1 y c3:**
  1. Inbox de MassTransit.
  2. `postulacion_seguimiento`.
  3. `ServicioAvisos`, que guarda el aviso antes de enviarlo.
  4. Envío por WhatsApp P-02 o por correo, según el opt-in.
  5. Registro del resultado.
- **Aislado:** los eventos no pasan por el intercambio general. Por eso el índice de respuesta (Postulaciones) y los avisos en tiempo real no reciben datos falsos.
- **Sin envíos reales:** los candidatos son los sembrados de `@nextalent.mx`.
  - candidato1 a candidato3 tienen WhatsApp vinculado, así que les toca el simulador de WhatsApp.
  - candidato4 no tiene WhatsApp; recibe correo, y su dominio va al simulador de correo.
- **Limpieza:** las postulaciones de la prueba tienen el prefijo `c4a9b000-<corrida>`. Al terminar se borran sus filas de `notificacion` y `postulacion_seguimiento` (usa `--conservar` para revisarlas).

## Resultados (1000 eventos, 25 publicaciones en paralelo)

| Medida | Corrida 1 | Corrida 2 |
|---|---|---|
| Publicación de los 1000 eventos | 4.0 s (251 msg/s) | 4.0 s |
| Avisos enviados | **1000 / 1000** | **1000 / 1000** |
| Pendientes / fallidos / duplicados | 0 / 0 / 0 | 0 / 0 / 0 |
| Por canal | WhatsApp 750 · correo 250 | WhatsApp 750 · correo 250 |
| Tiempo total, del primer evento al último aviso | 17.2 s | 13.6 s |
| Rendimiento | 58 avisos/s | 73 avisos/s |
| Latencia evento → aviso: p50 / p95 / máx | 7 s / 12 s / 13 s | 5 s / 9 s / 9 s |
| Pico de mensajes en la cola | 869 | 765 |

La salida completa está en `carga-notificaciones-evidencia-2026-11-29.txt`.

## Cómo leerlo

- **La latencia aquí es de cola, no de proceso.** Llegan 1000 eventos en 4 s y la cola se vacía a unos 60–70 por segundo, así que el último espera unos 10 s. Un cambio de estatus aislado se avisa en alrededor de 1 s (corrida de 8 eventos: máximo de 1 s).
- **La resolución es de 1 s**, porque `cambiado_en` y `enviada_en` son `datetime2(0)`, la convención del paquete de BD.
- **Hay margen de sobra.** El rendimiento medido equivale a más de 200 000 avisos por hora, muy por encima del volumen del prototipo. Si hiciera falta más, se puede subir la concurrencia del consumidor (`ConcurrentMessageLimit`) sin cambiar el código de negocio.
- **Lo que no mide:** el envío real por WhatsApp Cloud API, que hoy es simulado. Con Meta, el límite lo pondría la cuota de mensajes del número.

## Cómo repetirlo

Con `docker compose` arriba, desde la raíz del repo (lee las credenciales de `.env` sin imprimirlas):

```powershell
node docs/pruebas/carga-notificaciones.mjs 1000 25
```
