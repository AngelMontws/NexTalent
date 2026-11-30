/**
 * NexTalent — NotificacionesReclutador
 * Muestra nuevos avisos y prepara mensajes de WhatsApp sin enviarlos automáticamente.
 * Los nombres propios están en español; React, HTML y Tailwind mantienen su sintaxis oficial.
 */
import { useState } from 'react';
import { BellRing, CheckCheck, Clipboard, MessageCircle, ShieldCheck, Smartphone } from 'lucide-react';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import type { NotificacionReclutador } from '../tipos';
/** Consulta los avisos y permite abrir un mensaje preparado en WhatsApp. */
export default function NotificacionesReclutador({ alConfigurar: alConfigurar }: { alConfigurar: () => void ;}) {
  const { notificacionesReclutador, preferenciasReclutador, marcarNotificacionesLeidas, marcarNotificacionLeida, notificar } = usarAplicacion();
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [seleccionadas, establecerSeleccionadas] = useState<string | null>(null);
  const sinLeer = notificacionesReclutador.filter(elemento => !elemento.leida).length;
  /** Abre un aviso y lo marca como leído (NT-041). */
  const abrir = (elemento: NotificacionReclutador) => { establecerSeleccionadas(elemento.identificador); if (!elemento.leida) marcarNotificacionLeida(elemento.identificador); };
  const actual = notificacionesReclutador.find(elemento => elemento.identificador === seleccionadas) || notificacionesReclutador[0];
  /** Ejecuta la operación mensaje dentro del frontend. */
  // Texto del Manual de Identidad (07 · Mensajes y notificaciones): sin datos personales del candidato.
  const mensaje = (elemento: NotificacionReclutador) => elemento.moderacion
    ? (elemento.moderacion === 'Aprobada'
      ? `NexTalent | Vacante revisada
Revisamos los reportes de «${elemento.tituloVacante}» y sigue publicada.`
      : `NexTalent | Vacante cerrada por moderación
«${elemento.tituloVacante}» recibió reportes y un administrador la cerró.
Te enviamos el motivo por correo.`)
    : elemento.venceEn
    ? `NexTalent | Vacante por vencer
Tu vacante «${elemento.tituloVacante}» vence el ${new Date(elemento.venceEn).toLocaleDateString('es-MX', { timeZone: 'America/Mexico_City' })}.
Renuévala 30 días más desde «Publicar vacante» o se cerrará sola.`
    : `NexTalent | Nueva postulación\nUna persona se postuló a tu vacante.\nPuesto: ${elemento.tituloVacante}\nFolio: ${elemento.folio}\nConsulta el perfil en NexTalent para revisar la postulación.`;
  const puedeEnviarWhatsApp = preferenciasReclutador.aceptaWhatsapp && /^\d{10}$/.test(preferenciasReclutador.celular);
  /** Ejecuta la operación copia dentro del frontend. */
  const copia = async () => { if (!actual) return; try { await navigator.clipboard.writeText(mensaje(actual)); notificar('Mensaje de WhatsApp copiado') ;} catch { notificar('La copia no está disponible en este navegador') ;} };
  // Vista: organiza los elementos que la persona puede consultar o utilizar.
  return <div className="mx-auto max-w-5xl min-w-0 space-y-6"><div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end"><div><p className="text-xs font-extrabold uppercase tracking-[.2em] text-[#806000] dark:text-[#D4AF36]">Gestión de talento</p><h1 className="mt-2 text-2xl font-extrabold sm:text-3xl">Notificaciones</h1><p className="mt-2 text-sm leading-6 text-slate-500 dark:text-slate-300">Aquí llegan las nuevas postulaciones y el aviso de las vacantes que están por vencer.</p></div><button className="boton-secundario shrink-0" onClick={alConfigurar}><Smartphone size={16} /> Configurar WhatsApp</button></div>
    <div className="grid min-w-0 gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(0,.85fr)]"><section className="panel min-w-0 p-4 sm:p-6"><div className="mb-4 flex flex-wrap items-center justify-between gap-x-3 gap-y-2"><h2 className="font-bold">Bandeja de avisos</h2><div className="flex flex-wrap items-center gap-2"><span className="insignia whitespace-nowrap bg-[#F6F0B3] text-[#654B00]">{sinLeer} sin leer de {notificacionesReclutador.length}</span>{sinLeer > 0 && <button type="button" className="boton-discreto !min-h-9 !px-2 !text-xs" onClick={marcarNotificacionesLeidas}><CheckCheck size={14} /> Marcar todas</button>}</div></div>{notificacionesReclutador.length === 0 ? <div className="rounded-xl border border-dashed border-[#DDCEA3] p-8 text-center"><BellRing className="mx-auto mb-3 text-[#806000] dark:text-[#D4AF36]" /><h3 className="font-bold">Sin nuevas postulaciones</h3><p className="mt-2 text-xs leading-6 text-slate-500">Cuando alguien se postule a una de tus vacantes, el aviso aparecerá aquí al instante.</p></div> : <div className="space-y-3">{notificacionesReclutador.map(elemento => <button key={elemento.identificador} onClick={() => abrir(elemento)} className={`w-full min-w-0 rounded-xl border p-4 text-left transition ${actual?.identificador === elemento.identificador ? 'border-[#CD9901] bg-[#F6F0B3]/45 dark:bg-[#514324]/60' : 'border-slate-200 hover:bg-slate-50 dark:border-slate-700 dark:hover:bg-[#393222]'}`}><div className="flex items-start justify-between gap-3"><div className="min-w-0"><p className={`flex items-center gap-2 break-words text-sm ${elemento.leida ? 'font-semibold text-slate-600 dark:text-slate-300' : 'font-bold'}`}>{!elemento.leida && <span className="h-2 w-2 shrink-0 rounded-full bg-[#CD9901]" aria-label="Sin leer" />}{elemento.candidato}</p><p className="mt-1 break-words text-xs text-slate-500 dark:text-slate-300">{elemento.tituloVacante} · {elemento.empresa}</p></div><span className="insignia shrink-0 bg-[#F6F0B3] text-[#654B00]">{elemento.folio}</span></div><p className="mt-3 text-xs text-slate-500 dark:text-slate-300">{new Date(elemento.fechaCreacion).toLocaleString('es-MX')}</p></button>)}</div>}</section>
      <aside className="panel min-w-0 self-start p-4 sm:p-6"><div className="flex items-center gap-2"><MessageCircle size={19} className="text-[#997100]" /><h2 className="font-bold">Aviso por WhatsApp</h2></div><div className="mt-4 rounded-xl border border-[#E6D9AE] bg-[#FFFDF3] p-4 text-sm leading-6 text-[#3D3012] dark:border-[#66522B] dark:bg-[#332B1D] dark:text-[#F6F0B3]">{actual ? <p className="whitespace-pre-wrap break-words">{mensaje(actual)}</p> : <p>Realiza una postulación para generar una vista previa de mensaje.</p>}</div><div className="mt-4 flex flex-wrap gap-2"><button type="button" className="boton-secundario flex-1" disabled={!actual} onClick={copia}><Clipboard size={16} /> Copiar mensaje</button><button type="button" className="boton-principal flex-1" disabled={!actual || !puedeEnviarWhatsApp} onClick={() => { if (actual && puedeEnviarWhatsApp) { window.open(`https://wa.me/52${preferenciasReclutador.celular}?text=${encodeURIComponent(mensaje(actual))}`, '_blank', 'noopener,noreferrer') ;} }}><MessageCircle size={16} /> Abrir WhatsApp</button></div><div className="mt-4 flex items-start gap-2 rounded-lg bg-[#F6F0B3]/55 p-3 text-xs leading-5 text-[#4B380D] dark:bg-[#514324]/40 dark:text-[#F6F0B3]"><ShieldCheck size={16} className="mt-0.5 shrink-0" /><p>{puedeEnviarWhatsApp ? 'El botón abre WhatsApp con un mensaje listo para que tú decidas enviarlo. No hay envío automático.' : 'Para habilitar “Abrir WhatsApp”, agrega tu celular de 10 dígitos y activa tu consentimiento en Mi cuenta. Sin backend no se reciben mensajes automáticos.'}</p></div></aside></div>
  </div>;
}
