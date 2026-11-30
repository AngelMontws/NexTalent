// Prueba de carga de Notificaciones (fase 5 de Backend 2).
// Manda N eventos EstatusCambiado directo a la cola de Notificaciones (EstatusCambiadoConsumidor), como si
// Postulaciones los hubiera publicado, y mide en SQL cuánto tarda en guardarlos y enviarlos (WhatsApp P-02 o correo).
// Solo usa la cola de Notificaciones: el índice de respuesta y los avisos en tiempo real no reciben estos eventos.
// Los candidatos son los sembrados de @nextalent.mx: el correo va al simulador y no sale nada real.
//
// Uso (con docker compose arriba):  node docs/pruebas/carga-notificaciones.mjs [N=1000] [concurrencia=25] [--conservar]
// Al terminar borra las filas de la prueba (salvo --conservar). Lee las credenciales de .env sin imprimirlas.
import { readFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { randomUUID, randomBytes } from 'node:crypto';

const args = process.argv.slice(2).filter(a => !a.startsWith('--'));
const N = Number(args[0] ?? 1000);
const CONCURRENCIA = Number(args[1] ?? 25);
const CONSERVAR = process.argv.includes('--conservar');
const LIMITE_MS = 10 * 60 * 1000;

const env = Object.fromEntries(readFileSync(new URL('../../.env', import.meta.url), 'utf8').split(/\r?\n/)
  .filter(l => /^[A-Z_]+=/.test(l)).map(l => [l.slice(0, l.indexOf('=')), l.slice(l.indexOf('=') + 1)]));
const RABBIT = 'http://localhost:15672/api';
const auth = { Authorization: 'Basic ' + Buffer.from(`${env.RABBITMQ_USER}:${env.RABBITMQ_PASSWORD}`).toString('base64') };
const COLA = 'EstatusCambiadoConsumidor';

// Identificadores con prefijo fijo para encontrar (y borrar) solo las filas de esta corrida.
const corrida = randomBytes(2).toString('hex');
const PREFIJO = `c4a9b000-${corrida}`;
const idPostulacion = i => `${PREFIJO}-4000-8000-${i.toString(16).padStart(12, '0')}`;
const CANDIDATOS = ['33333333-3333-3333-3333-333333333301', '33333333-3333-3333-3333-333333333302',
  '33333333-3333-3333-3333-333333333303', '33333333-3333-3333-3333-333333333304'];

const sql = consulta => execFileSync('docker', ['exec', 'nextalent-sqlserver', 'bash', '-c',
  `/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I -b -d NexTalentDb -h -1 -W -s "|" -Q "SET NOCOUNT ON; ${consulta}"`],
  { encoding: 'utf8', env: { ...process.env, MSYS_NO_PATHCONV: '1' } }).trim();
const cola = async () => (await (await fetch(`${RABBIT}/queues/%2F/${COLA}`, { headers: auth })).json());

const publicar = async i => {
  const ahora = new Date().toISOString();
  const cuerpo = {
    messageId: randomUUID(), conversationId: randomUUID(), sentTime: ahora,
    destinationAddress: `rabbitmq://rabbitmq/${COLA}`,
    messageType: ['urn:message:NexTalent.Contracts:EstatusCambiado'],
    message: {
      eventoId: randomUUID(), ocurridoEn: ahora, postulacionId: idPostulacion(i), folio: `CARGA-${String(i).padStart(5, '0')}`,
      candidatoId: CANDIDATOS[i % CANDIDATOS.length], vacanteId: randomUUID(), empresaId: randomUUID(),
      tituloVacante: 'Prueba de carga de notificaciones', nombreEmpresa: 'NexTalent QA',
      estadoAnterior: 'Vista', estadoNuevo: 'EnRevision', causa: 'Avance', cambiadoEn: ahora, secuencia: 1, mensajeCandidato: null,
    },
    headers: {},
  };
  const r = await fetch(`${RABBIT}/exchanges/%2F/${COLA}/publish`, {
    method: 'POST', headers: { ...auth, 'Content-Type': 'application/json' },
    body: JSON.stringify({ routing_key: '', payload: JSON.stringify(cuerpo), payload_encoding: 'string',
      properties: { content_type: 'application/vnd.masstransit+json', delivery_mode: 2, message_id: cuerpo.messageId } }),
  });
  const { routed } = await r.json();
  if (!routed) throw new Error(`El mensaje ${i} no llegó a la cola`);
};

const filtro = `postulacion_id LIKE '${PREFIJO}%'`;
const resumen = () => {
  const [procesadas, enviadas, pendientes, fallidas] = sql(
    `SELECT COUNT(DISTINCT postulacion_id), COUNT(DISTINCT CASE WHEN estado_envio='Enviada' THEN postulacion_id END), ` +
    `SUM(CASE WHEN estado_envio='Pendiente' THEN 1 ELSE 0 END), SUM(CASE WHEN estado_envio='Fallida' THEN 1 ELSE 0 END) ` +
    `FROM notificaciones.notificacion WHERE ${filtro}`).split('|').map(x => Number(x === 'NULL' ? 0 : x));
  return { procesadas, enviadas, pendientes, fallidas };
};

console.log(`Prueba de carga: ${N} eventos EstatusCambiado, ${CONCURRENCIA} en paralelo, corrida ${corrida}`);
const inicial = await cola();
console.log(`Cola ${COLA}: ${inicial.consumers} consumidor(es), ${inicial.messages ?? 0} mensajes antes de empezar`);

const t0 = Date.now();
let siguiente = 0;
await Promise.all(Array.from({ length: CONCURRENCIA }, async () => { while (siguiente < N) await publicar(siguiente++); }));
const tPublicado = Date.now();
console.log(`Publicados ${N} en ${((tPublicado - t0) / 1000).toFixed(1)} s (${Math.round(N / ((tPublicado - t0) / 1000))} msg/s)`);

let picoCola = 0, estado;
while (true) {
  const q = await cola();
  picoCola = Math.max(picoCola, (q.messages_ready ?? 0) + (q.messages_unacknowledged ?? 0));
  estado = resumen();
  process.stdout.write(`\r  t=${((Date.now() - t0) / 1000).toFixed(0)} s · en cola ${q.messages ?? 0} · procesadas ${estado.procesadas}/${N} · enviadas ${estado.enviadas}   `);
  if (estado.enviadas >= N && estado.pendientes === 0) break;
  if (Date.now() - t0 > LIMITE_MS) { console.log('\nSe alcanzó el límite de 10 min'); break; }
  await new Promise(r => setTimeout(r, 1000));
}
const tFin = Date.now();
console.log();

const [p50, p95, p99, max] = sql(
  `SELECT DISTINCT PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY ms) OVER (), PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY ms) OVER (), ` +
  `PERCENTILE_CONT(0.99) WITHIN GROUP (ORDER BY ms) OVER (), MAX(ms) OVER () FROM (SELECT postulacion_id, MIN(DATEDIFF(ms, cambiado_en, enviada_en)) ms ` +
  `FROM notificaciones.notificacion WHERE ${filtro} AND enviada_en IS NOT NULL GROUP BY postulacion_id) t`).split('|').map(Number);
const canales = sql(`SELECT canal + ':' + estado_envio + '=' + CAST(COUNT(*) AS varchar) FROM notificaciones.notificacion WHERE ${filtro} GROUP BY canal, estado_envio`).split(/\r?\n/).join(', ');
const duplicadas = Number(sql(`SELECT COUNT(*) FROM (SELECT postulacion_id, canal FROM notificaciones.notificacion WHERE ${filtro} GROUP BY postulacion_id, canal HAVING COUNT(*) > 1) d`));

const total = (tFin - t0) / 1000;
console.log('--- Resultado ---');
console.log(`Eventos: ${N} · con aviso enviado: ${estado.enviadas} · pendientes: ${estado.pendientes} · fallidos: ${estado.fallidas} · duplicados: ${duplicadas}`);
console.log(`Por canal: ${canales}`);
console.log(`Tiempo total (de publicar el primero al último enviado): ${total.toFixed(1)} s · rendimiento: ${(N / total).toFixed(0)} avisos/s`);
// cambiado_en y enviada_en son datetime2(0) (convención de BD): la latencia tiene resolución de 1 s.
console.log(`Latencia evento → aviso enviado (resolución 1 s): p50 ${Math.round(p50 / 1000)} s · p95 ${Math.round(p95 / 1000)} s · p99 ${Math.round(p99 / 1000)} s · máx ${Math.round(max / 1000)} s`);
console.log(`Pico de mensajes en la cola: ${picoCola}`);

if (!CONSERVAR) {
  sql(`DELETE FROM notificaciones.notificacion WHERE ${filtro}; DELETE FROM notificaciones.postulacion_seguimiento WHERE ${filtro};`);
  console.log('Filas de la prueba borradas (usa --conservar para revisarlas).');
}
