/**
 * NexTalent — notificaciones
 * Bandeja web del reclutador (NT-041) en Notificaciones (Backend 2), por el gateway en /api/notificaciones.
 * Los avisos se guardan en el servidor: no se pierden al recargar ni si el reclutador no estaba conectado.
 */
import { pedir } from './cliente';
import type { NotificacionReclutador } from '../tipos';

interface AvisoWeb {
  id: string; tipo: string; postulacionId: string | null; vacanteId: string | null; folio: string | null;
  tituloVacante: string | null; nombreEmpresa: string | null; creadaEn: string; leidaEn: string | null;
  venceEn?: string | null;
}

const fecha = (iso: string) => new Date(iso).toLocaleDateString('es-MX', { day: '2-digit', month: 'short', timeZone: 'America/Mexico_City' });

const aPantalla = (a: AvisoWeb): NotificacionReclutador => a.tipo.startsWith('VacanteModerada:') ? ({
  // HU-08.03: un administrador revisó los reportes de la vacante. El motivo llega por correo.
  identificador: a.id, candidato: a.tipo.endsWith('Aprobada') ? 'Tu vacante pasó la revisión' : 'Tu vacante fue cerrada por moderación',
  tituloVacante: a.tituloVacante ?? 'Vacante', empresa: a.nombreEmpresa ?? '', folio: 'Moderación',
  fechaCreacion: a.creadaEn, leida: a.leidaEn !== null, moderacion: a.tipo.endsWith('Aprobada') ? 'Aprobada' : 'Rechazada'
}) : a.tipo === 'VacantePorVencer' ? ({
  // HU-03.03: Vacantes avisa 3 días antes de que caduque para que el reclutador la renueve.
  identificador: a.id, candidato: 'Tu vacante está por vencer', tituloVacante: a.tituloVacante ?? 'Vacante',
  empresa: a.nombreEmpresa ?? '', folio: a.venceEn ? `Vence ${fecha(a.venceEn)}` : 'Por vencer',
  fechaCreacion: a.creadaEn, leida: a.leidaEn !== null, venceEn: a.venceEn ?? undefined
}) : ({
  identificador: a.id, idPostulacion: a.postulacionId ?? undefined,
  // El Manual de Identidad pide no mostrar datos personales en el aviso: "Una persona se postuló".
  candidato: 'Nueva postulación', tituloVacante: a.tituloVacante ?? 'Vacante', empresa: a.nombreEmpresa ?? '',
  folio: a.folio ?? '', fechaCreacion: a.creadaEn, leida: a.leidaEn !== null
});

export async function listarAvisos(): Promise<NotificacionReclutador[]> {
  return (await pedir<AvisoWeb[]>('/api/notificaciones')).map(aPantalla);
}

export const marcarLeida = (id: string) => pedir<void>(`/api/notificaciones/${id}/leida`, { metodo: 'PATCH' });

export const marcarTodasLeidas = () => pedir<void>('/api/notificaciones/leidas', { metodo: 'POST' });
