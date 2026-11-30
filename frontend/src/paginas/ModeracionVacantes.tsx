/**
 * NexTalent — ModeracionVacantes
 * HU-08.03: el administrador revisa las vacantes que se ocultaron por 3 reportes (HU-08.02).
 * «Volver a publicar» (motivo opcional) o «Cerrar» (motivo obligatorio): todo queda en la bitácora de moderación,
 * al reclutador le llega el aviso y, si se cierra, los candidatos pendientes pasan a «No seleccionado».
 */
import { useCallback, useEffect, useState } from 'react';
import { Check, Flag, RefreshCw, ShieldAlert, X } from 'lucide-react';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import { mensajeDeError } from '../api/cliente';
import { MOTIVOS_REPORTE, moderarVacante, vacantesReportadas, type VacanteReportada } from '../api/vacantes';
import { formatearSalario } from '../datos';
import { TituloPantalla } from '../componentes/ComponentesUI';
import VentanaModal from '../componentes/VentanaModal';

const MOTIVO_MINIMO = 5;
const MOTIVO_MAXIMO = 500;
const fecha = (iso: string | null) => iso ? new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleString('es-MX', { dateStyle: 'medium', timeStyle: 'short' }) : '—';
const nombreMotivo = (m: string) => (MOTIVOS_REPORTE as Record<string, string>)[m] ?? m;
const plural = (n: number) => (n === 1 ? '' : 's');

export default function ModeracionVacantes() {
  const { notificar, recargarCatalogo } = usarAplicacion();
  const [lista, establecerLista] = useState<VacanteReportada[]>([]);
  const [cargando, establecerCargando] = useState(true);
  const [decision, establecerDecision] = useState<{ vacante: VacanteReportada; aprobar: boolean } | null>(null);
  const [motivo, establecerMotivo] = useState('');
  const [ocupado, establecerOcupado] = useState(false);

  const cargar = useCallback(async () => {
    establecerCargando(true);
    try { establecerLista(await vacantesReportadas()); }
    catch (error) { notificar(mensajeDeError(error)); }
    finally { establecerCargando(false); }
  }, [notificar]);
  useEffect(() => { void cargar(); }, [cargar]);

  const abrir = (vacante: VacanteReportada, aprobar: boolean) => { establecerMotivo(''); establecerDecision({ vacante, aprobar }); };

  const confirmar = async () => {
    if (!decision) return;
    establecerOcupado(true);
    try {
      await moderarVacante(decision.vacante.id, decision.aprobar, motivo);
      notificar(decision.aprobar
        ? `«${decision.vacante.titulo}» vuelve a estar publicada`
        : `«${decision.vacante.titulo}» se cerró; se avisó a la empresa y a los candidatos`);
      establecerDecision(null);
      void recargarCatalogo();
      await cargar();
    } catch (error) { notificar(mensajeDeError(error)); }
    finally { establecerOcupado(false); }
  };

  const largo = motivo.trim().length;
  const motivoValido = decision?.aprobar ? largo === 0 || largo >= MOTIVO_MINIMO : largo >= MOTIVO_MINIMO;

  return <div className="mx-auto max-w-[940px] space-y-6">
    <TituloPantalla sobretitulo="Administración" titulo="Vacantes reportadas" subtitulo="Con 3 reportes de personas distintas una vacante se oculta de la búsqueda hasta que decides: volver a publicarla o cerrarla." />
    <section className="panel p-5 sm:p-6">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h2 className="font-bold">Pendientes de revisión</h2>
        <div className="flex items-center gap-2">
          <span className="insignia bg-[#F6F0B3] text-[#654B00]">{lista.length} pendiente{plural(lista.length)}</span>
          <button type="button" className="boton-discreto !min-h-9 !px-2 !text-xs" onClick={() => void cargar()} disabled={cargando}><RefreshCw size={14} /> Actualizar</button>
        </div>
      </div>
      {cargando ? <p className="text-sm text-slate-500">Cargando…</p>
        : lista.length === 0
          ? <div className="rounded-xl border border-dashed border-[#DDCEA3] p-8 text-center"><ShieldAlert className="mx-auto mb-3 text-[#806000] dark:text-[#D4AF36]" /><h3 className="font-bold">No hay vacantes ocultas por reportes</h3><p className="mt-2 text-xs leading-6 text-slate-500">Cuando una vacante junte 3 reportes aparecerá aquí.</p></div>
          : <ul className="space-y-3">{lista.map(v => <li key={v.id} className="rounded-xl border border-slate-200 p-4 dark:border-slate-700">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div className="min-w-0"><p className="break-words font-bold">{v.titulo}</p><p className="text-xs text-slate-500">{v.nombreEmpresa} · {v.ubicacion} · {v.modalidad} · {formatearSalario(v.salarioMin)} – {formatearSalario(v.salarioMax)}</p></div>
              <span className="insignia bg-red-50 text-red-700 dark:bg-red-900/30 dark:text-red-200"><Flag size={12} /> {v.totalReportes} reporte{plural(v.totalReportes)}</span>
            </div>
            <div className="mt-3 flex flex-wrap gap-1.5">{v.motivosReporte.map((m, i) => <span key={i} className="insignia bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200">{nombreMotivo(m)}</span>)}</div>
            <p className="mt-2 text-xs text-slate-400">Último reporte: {fecha(v.ultimoReporteEn)}</p>
            <div className="mt-3 flex flex-wrap justify-end gap-2">
              <button type="button" className="boton-secundario" onClick={() => abrir(v, false)}><X size={16} /> Cerrar vacante</button>
              <button type="button" className="boton-principal" onClick={() => abrir(v, true)}><Check size={16} /> Volver a publicar</button>
            </div>
          </li>)}</ul>}
    </section>
    {decision && <VentanaModal titulo={decision.aprobar ? 'Volver a publicar' : 'Cerrar vacante'} narrow onClose={() => establecerDecision(null)}>
      <div className="space-y-4">
        <p className="text-sm leading-6">{decision.aprobar
          ? <>«<strong>{decision.vacante.titulo}</strong>» volverá a aparecer en la búsqueda.</>
          : <>«<strong>{decision.vacante.titulo}</strong>» se cerrará: las postulaciones pendientes pasan a «No seleccionado» y la empresa recibe el motivo por correo.</>}</p>
        <label className="block"><span className="etiqueta-campo">Motivo {decision.aprobar ? '(opcional)' : '*'}</span>
          <textarea className="campo min-h-24" maxLength={MOTIVO_MAXIMO} value={motivo} onChange={e => establecerMotivo(e.target.value)} placeholder={decision.aprobar ? 'Ej.: Revisamos los reportes y la vacante es legítima.' : 'Ej.: Pide un pago a los candidatos.'} autoFocus /></label>
        {!motivoValido && <p className="text-xs text-slate-500">Escribe al menos {MOTIVO_MINIMO} caracteres.</p>}
        <div className="flex flex-wrap justify-end gap-2">
          <button type="button" className="boton-secundario" onClick={() => establecerDecision(null)}>Cancelar</button>
          <button type="button" className="boton-principal" disabled={!motivoValido || ocupado} onClick={() => void confirmar()}>{ocupado ? 'Guardando…' : decision.aprobar ? 'Volver a publicar' : 'Cerrar vacante'}</button>
        </div>
      </div>
    </VentanaModal>}
  </div>;
}
