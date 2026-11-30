/**
 * NexTalent — VerificacionEmpresas
 * HU-08.01: cola de empresas del administrador, de la más antigua a la más reciente.
 * Aprobar o rechazar exige motivo; queda en la bitácora (no editable) y los reclutadores reciben un correo.
 */
import { useCallback, useEffect, useState } from 'react';
import { Building2, Check, RefreshCw, X } from 'lucide-react';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import { mensajeDeError } from '../api/cliente';
import * as apiEmpresas from '../api/empresas';
import { TituloPantalla } from '../componentes/ComponentesUI';
import { formatearFecha } from '../datos';

const FILTROS: { valor: apiEmpresas.EstadoEmpresa | ''; texto: string }[] = [
  { valor: 'Pendiente', texto: 'Pendientes' }, { valor: 'Aprobada', texto: 'Aprobadas' }, { valor: 'Rechazada', texto: 'Rechazadas' }, { valor: '', texto: 'Todas' }
];

export default function VerificacionEmpresas() {
  const { notificar } = usarAplicacion();
  const [filtro, establecerFiltro] = useState<apiEmpresas.EstadoEmpresa | ''>('Pendiente');
  const [empresas, establecerEmpresas] = useState<apiEmpresas.EmpresaEnCola[]>([]);
  const [motivos, establecerMotivos] = useState<Record<string, string>>({});
  const [cargando, establecerCargando] = useState(true);
  const [ocupado, establecerOcupado] = useState<string | null>(null);

  const cargar = useCallback(async () => {
    establecerCargando(true);
    try { establecerEmpresas(await apiEmpresas.listarEmpresas(filtro)); }
    catch (error) { notificar(mensajeDeError(error)); }
    finally { establecerCargando(false); }
  }, [filtro, notificar]);
  useEffect(() => { void cargar(); }, [cargar]);

  const decidir = async (empresa: apiEmpresas.EmpresaEnCola, aprobar: boolean) => {
    const motivo = (motivos[empresa.empresaId] ?? '').trim();
    if (motivo.length < 5) { notificar('Escribe el motivo (mínimo 5 caracteres).'); return; }
    establecerOcupado(empresa.empresaId);
    try {
      await apiEmpresas.decidirEmpresa(empresa.empresaId, aprobar, motivo);
      notificar(aprobar ? `«${empresa.nombre}» aprobada: ya puede publicar` : `«${empresa.nombre}» rechazada`);
      await cargar();
    } catch (error) { notificar(mensajeDeError(error)); }
    finally { establecerOcupado(null); }
  };

  return <div className="mx-auto max-w-[940px] space-y-6">
    <TituloPantalla sobretitulo="Administración" titulo="Empresas por verificar" subtitulo="Revisa cada empresa antes de que publique. Aprobar o rechazar requiere un motivo, queda en la bitácora y sus reclutadores reciben un correo." />
    <section className="panel p-5 sm:p-6">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <div className="flex flex-wrap gap-1" role="tablist" aria-label="Filtrar empresas">{FILTROS.map(f => <button key={f.texto} type="button" role="tab" aria-selected={filtro === f.valor} onClick={() => establecerFiltro(f.valor)} className={`min-h-9 rounded-xl px-3 text-xs font-semibold ${filtro === f.valor ? 'bg-[#CD9901] text-[#302817]' : 'text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800'}`}>{f.texto}</button>)}</div>
        <button type="button" className="boton-discreto !min-h-9 !px-2 !text-xs" onClick={() => void cargar()} disabled={cargando}><RefreshCw size={14} /> Actualizar</button>
      </div>
      {cargando ? <p className="text-sm text-slate-500">Cargando…</p>
        : empresas.length === 0 ? <div className="rounded-xl border border-dashed border-[#DDCEA3] p-8 text-center"><Building2 className="mx-auto mb-3 text-[#806000] dark:text-[#D4AF36]" /><h2 className="font-bold">{filtro === 'Pendiente' ? 'No hay empresas pendientes' : 'Sin empresas en esta vista'}</h2><p className="mt-2 text-xs leading-6 text-slate-500">Cuando una empresa se registre, aparecerá aquí para revisión.</p></div>
        : <ul className="space-y-3">{empresas.map(e => <li key={e.empresaId} className="rounded-xl border border-slate-200 p-4 dark:border-slate-700">
          <div className="flex flex-wrap items-start justify-between gap-2"><div className="min-w-0"><h3 className="font-bold">{e.nombre}</h3><p className="mt-1 text-xs text-slate-500">RFC <strong className="font-mono">{e.rfc}</strong> · Registrada el {formatearFecha(e.creadaEn.endsWith('Z') ? e.creadaEn : `${e.creadaEn}Z`)}</p></div><span className={`insignia ${e.estado === 'Aprobada' ? 'bg-emerald-50 text-emerald-800' : e.estado === 'Rechazada' ? 'bg-rose-50 text-rose-700' : 'bg-[#FEF9DF] text-[#745500]'}`}>{e.estado}</span></div>
          {e.reclutadores.length > 0 && <p className="mt-2 text-xs text-slate-600 dark:text-slate-300">Reclutadores: {e.reclutadores.join(', ')}</p>}
          {e.ultimoMotivo && <p className="mt-2 text-xs text-slate-500">Motivo registrado: «{e.ultimoMotivo}»</p>}
          {e.estado === 'Pendiente' && <>
            <label className="mt-3 block"><span className="etiqueta-campo">Motivo de la decisión *</span><textarea className="campo min-h-20" maxLength={500} placeholder="Ej. RFC y acta constitutiva verificados" value={motivos[e.empresaId] ?? ''} onChange={evento => establecerMotivos(m => ({ ...m, [e.empresaId]: evento.target.value }))} /></label>
            <div className="mt-3 flex flex-wrap justify-end gap-2"><button type="button" className="boton-secundario" disabled={ocupado === e.empresaId} onClick={() => void decidir(e, false)}><X size={16} /> Rechazar</button><button type="button" className="boton-principal" disabled={ocupado === e.empresaId} onClick={() => void decidir(e, true)}><Check size={16} /> Aprobar</button></div>
          </>}
        </li>)}</ul>}
    </section>
  </div>;
}
