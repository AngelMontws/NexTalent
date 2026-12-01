/**
 * NexTalent — VigenciaVacantes
 * HU-03.03: lista las vacantes activas del reclutador con su fecha de vencimiento,
 * y permite renovarlas 30 días más o cerrarlas a mano (RN-04).
 */
import { useState } from 'react';
import { CalendarClock, RefreshCw, XCircle } from 'lucide-react';
import * as apiVacantes from '../api/vacantes';
import { mensajeDeError } from '../api/cliente';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import type { Vacante } from '../tipos';
import VentanaModal from './VentanaModal';

const DIA = 24 * 60 * 60 * 1000;
const fecha = (iso: string) => new Date(iso).toLocaleDateString('es-MX', { day: '2-digit', month: 'short', year: 'numeric', timeZone: 'America/Mexico_City' });

/** Días que faltan para que caduque (0 = vence hoy). */
const diasRestantes = (v: Vacante) => v.fechaVencimiento ? Math.max(0, Math.ceil((new Date(v.fechaVencimiento).getTime() - Date.now()) / DIA)) : null;

export default function VigenciaVacantes({ vacantes, cerradas = [], total, puedeGestionar }: { vacantes: Vacante[]; cerradas?: Vacante[]; total: number; puedeGestionar: boolean }) {
  const { recargarCatalogo, notificar } = usarAplicacion();
  const [ocupada, establecerOcupada] = useState<string | null>(null);
  const [porCerrar, establecerPorCerrar] = useState<Vacante | null>(null);

  const ejecutar = async (vacante: Vacante, accion: 'renovar' | 'republicar' | 'cerrar') => {
    establecerOcupada(vacante.identificador);
    try {
      if (accion === 'cerrar') await apiVacantes.cerrarVacante(vacante.identificador);
      else await apiVacantes.renovarVacante(vacante.identificador);
      await recargarCatalogo();
      notificar(
        accion === 'renovar' ? `«${vacante.titulo}» se renovó 30 días más`
          : accion === 'republicar' ? `«${vacante.titulo}» volvió a publicarse por 30 días`
            : `«${vacante.titulo}» se cerró. Las postulaciones pendientes pasan a «No seleccionado».`
      );
    } catch (error) {
      notificar(mensajeDeError(error));
    } finally {
      establecerOcupada(null);
      establecerPorCerrar(null);
    }
  };

  return <div className="panel p-5">
    <div className="flex items-baseline justify-between gap-3"><p className="text-sm font-semibold">Tus vacantes activas</p><p className="text-xs text-slate-500">{total} publicaciones totales</p></div>
    <p className="mt-2 text-3xl font-extrabold">{vacantes.length}</p>
    {vacantes.length > 0 && <ul className="mt-4 space-y-3 border-t border-slate-100 pt-4 dark:border-slate-800">
      {vacantes.map(v => {
        const dias = diasRestantes(v);
        const urgente = dias !== null && dias <= 3;
        return <li key={v.identificador} className="min-w-0">
          <p className="break-words text-sm font-bold">{v.titulo}</p>
          <p className={`mt-1 flex items-center gap-1 text-xs ${urgente ? 'font-semibold text-red-700 dark:text-red-300' : 'text-slate-500 dark:text-slate-300'}`}>
            <CalendarClock size={13} className="shrink-0" />
            {v.fechaVencimiento ? <>Vence el {fecha(v.fechaVencimiento)} · {dias === 0 ? 'hoy' : `${dias} ${dias === 1 ? 'día' : 'días'}`}</> : 'Sin fecha de vencimiento'}
          </p>
          {puedeGestionar && <div className="mt-2 flex flex-wrap gap-2">
            <button type="button" className="boton-secundario !min-h-8 !px-2 !text-xs" disabled={ocupada !== null} onClick={() => void ejecutar(v, 'renovar')}><RefreshCw size={13} /> {ocupada === v.identificador ? 'Renovando…' : 'Renovar 30 días'}</button>
            <button type="button" className="boton-discreto !min-h-8 !px-2 !text-xs text-red-700 dark:text-red-300" disabled={ocupada !== null} onClick={() => establecerPorCerrar(v)}><XCircle size={13} /> Cerrar vacante</button>
          </div>}
        </li>;
      })}
    </ul>}
    {cerradas.length > 0 && <div className="mt-5 border-t border-slate-100 pt-4 dark:border-slate-800">
      <p className="text-xs font-bold uppercase tracking-wider text-slate-500">Cerradas o vencidas ({cerradas.length})</p>
      <ul className="mt-3 space-y-3">
        {cerradas.map(v => <li key={v.identificador} className="min-w-0 rounded-xl bg-slate-50 p-3 dark:bg-slate-800/70">
          <p className="break-words text-sm font-bold">{v.titulo}</p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">Cerrada{v.fechaVencimiento ? ` · Venció el ${fecha(v.fechaVencimiento)}` : ''}</p>
          {puedeGestionar && <div className="mt-2 flex flex-wrap gap-2">
            <button type="button" className="boton-secundario !min-h-8 !px-2.5 !text-xs" disabled={ocupada !== null} onClick={() => void ejecutar(v, 'republicar')}><RefreshCw size={13} /> {ocupada === v.identificador ? 'Publicando…' : 'Volver a publicar'}</button>
          </div>}
        </li>)}
      </ul>
    </div>}
    {porCerrar && <VentanaModal titulo="Cerrar vacante" narrow onClose={() => establecerPorCerrar(null)}>
      <div className="space-y-4 text-sm leading-6">
        <p>¿Cerrar <strong>«{porCerrar.titulo}»</strong>? Dejará de aparecer en la búsqueda y las postulaciones que sigan pendientes pasarán a <strong>No seleccionado</strong>; a cada candidato le llegará el aviso.</p>
        <div className="flex flex-wrap justify-end gap-2">
          <button type="button" className="boton-secundario" onClick={() => establecerPorCerrar(null)}>Cancelar</button>
          <button type="button" className="boton-principal" disabled={ocupada !== null} onClick={() => void ejecutar(porCerrar, 'cerrar')}>{ocupada ? 'Cerrando…' : 'Cerrar vacante'}</button>
        </div>
      </div>
    </VentanaModal>}
  </div>;
}
