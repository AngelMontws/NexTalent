/**
 * NexTalent — ModeracionHabilidades
 * HU-02.01 criterio 4: el administrador revisa las habilidades que proponen candidatos y reclutadores.
 * Al aprobar puede corregir el nombre y la categoría; la habilidad entra al catálogo y ya se puede usar.
 */
import { useCallback, useEffect, useState } from 'react';
import { Check, ListChecks, RefreshCw, X } from 'lucide-react';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import { mensajeDeError } from '../api/cliente';
import * as apiVacantes from '../api/vacantes';
import { TituloPantalla } from '../componentes/ComponentesUI';

type Edicion = Record<string, { nombre: string; categoria: string }>;

export default function ModeracionHabilidades() {
  const { notificar, categoriasHabilidades, recargarCatalogo } = usarAplicacion();
  const [pendientes, establecerPendientes] = useState<apiVacantes.PropuestaHabilidad[]>([]);
  const [edicion, establecerEdicion] = useState<Edicion>({});
  const [cargando, establecerCargando] = useState(true);
  const [ocupado, establecerOcupado] = useState<string | null>(null);

  const cargar = useCallback(async () => {
    establecerCargando(true);
    try {
      const lista = await apiVacantes.propuestasPendientes();
      establecerPendientes(lista);
      establecerEdicion(Object.fromEntries(lista.map(p => [p.id, { nombre: p.nombre, categoria: p.categoria }])));
    } catch (error) {
      notificar(mensajeDeError(error));
    } finally {
      establecerCargando(false);
    }
  }, [notificar]);
  useEffect(() => { void cargar(); }, [cargar]);

  const decidir = async (propuesta: apiVacantes.PropuestaHabilidad, aprobar: boolean) => {
    establecerOcupado(propuesta.id);
    try {
      const datos = edicion[propuesta.id];
      const resultado = aprobar
        ? await apiVacantes.aprobarHabilidad(propuesta.id, datos.nombre.trim(), datos.categoria.trim())
        : await apiVacantes.rechazarHabilidad(propuesta.id);
      establecerPendientes(lista => lista.filter(p => p.id !== propuesta.id));
      notificar(aprobar ? `«${resultado.nombre}» ya está en el catálogo` : `«${resultado.nombre}» fue rechazada`);
      if (aprobar) void recargarCatalogo();
    } catch (error) {
      notificar(mensajeDeError(error));
    } finally {
      establecerOcupado(null);
    }
  };

  return <div className="mx-auto max-w-[940px] space-y-6">
    <TituloPantalla sobretitulo="Administración" titulo="Habilidades propuestas" subtitulo="Revisa las habilidades que piden agregar candidatos y reclutadores. Al aprobarla entra al catálogo; puedes corregir el nombre o la categoría antes." />
    <section className="panel p-5 sm:p-6">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2"><h2 className="font-bold">Pendientes de revisión</h2><div className="flex items-center gap-2"><span className="insignia bg-[#F6F0B3] text-[#654B00]">{pendientes.length} pendiente{pendientes.length !== 1 ? 's' : ''}</span><button type="button" className="boton-discreto !min-h-9 !px-2 !text-xs" onClick={() => void cargar()} disabled={cargando}><RefreshCw size={14} /> Actualizar</button></div></div>
      <datalist id="categorias-catalogo">{categoriasHabilidades.map(c => <option key={c} value={c} />)}</datalist>
      {cargando ? <p className="text-sm text-slate-500">Cargando…</p>
        : pendientes.length === 0 ? <div className="rounded-xl border border-dashed border-[#DDCEA3] p-8 text-center"><ListChecks className="mx-auto mb-3 text-[#9A7100]" /><h3 className="font-bold">No hay propuestas pendientes</h3><p className="mt-2 text-xs leading-6 text-slate-500">Cuando alguien proponga una habilidad desde «Mi cuenta», aparecerá aquí.</p></div>
        : <ul className="space-y-3">{pendientes.map(p => <li key={p.id} className="rounded-xl border border-slate-200 p-4 dark:border-slate-700">
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="block"><span className="etiqueta-campo">Nombre</span><input className="campo" maxLength={80} value={edicion[p.id]?.nombre ?? ''} onChange={e => establecerEdicion(ed => ({ ...ed, [p.id]: { ...ed[p.id], nombre: e.target.value } }))} /></label>
            <label className="block"><span className="etiqueta-campo">Categoría</span><input className="campo" list="categorias-catalogo" maxLength={60} value={edicion[p.id]?.categoria ?? ''} onChange={e => establecerEdicion(ed => ({ ...ed, [p.id]: { ...ed[p.id], categoria: e.target.value } }))} /></label>
          </div>
          <div className="mt-3 flex flex-wrap justify-end gap-2"><button type="button" className="boton-secundario" disabled={ocupado === p.id} onClick={() => void decidir(p, false)}><X size={16} /> Rechazar</button><button type="button" className="boton-principal" disabled={ocupado === p.id || !edicion[p.id]?.nombre.trim()} onClick={() => void decidir(p, true)}><Check size={16} /> Aprobar</button></div>
        </li>)}</ul>}
    </section>
  </div>;
}
