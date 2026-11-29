/**
 * NexTalent — ReclutadoresEmpresa
 * HU-01.02 c2: quien se registra con el RFC de una empresa que ya existe queda pendiente.
 * Un reclutador ya aprobado de esa empresa lo acepta aquí; después, el nuevo debe volver a iniciar sesión.
 */
import { useCallback, useEffect, useState } from 'react';
import { CheckCircle2, UserCheck, Users } from 'lucide-react';
import { aprobarReclutador, reclutadoresDeMiEmpresa, type ReclutadorDeEmpresa } from '../api/empresas';
import { ErrorApi, mensajeDeError } from '../api/cliente';
import { usarAplicacion } from '../contexto/ContextoAplicacion';

export default function ReclutadoresEmpresa() {
  const { notificar, sesion } = usarAplicacion();
  const [lista, establecerLista] = useState<ReclutadorDeEmpresa[] | null>(null);
  const [sinPermiso, establecerSinPermiso] = useState(false);
  const [ocupado, establecerOcupado] = useState<string | null>(null);

  const cargar = useCallback(async () => {
    try { establecerLista(await reclutadoresDeMiEmpresa()); establecerSinPermiso(false); }
    catch (error) {
      if (error instanceof ErrorApi && error.estado === 403) establecerSinPermiso(true);
      else notificar(mensajeDeError(error));
    }
  }, [notificar]);
  useEffect(() => { void cargar(); }, [cargar]);

  const aprobar = async (r: ReclutadorDeEmpresa) => {
    establecerOcupado(r.usuarioId);
    try {
      await aprobarReclutador(r.usuarioId);
      notificar(`${r.nombreContacto} ya puede publicar vacantes (al volver a iniciar sesión).`);
      await cargar();
    } catch (error) { notificar(mensajeDeError(error)); }
    finally { establecerOcupado(null); }
  };

  const pendientes = lista?.filter(r => !r.aprobadoEmpresa).length ?? 0;

  return <section className="panel p-5 sm:p-6">
    <div className="flex flex-wrap items-center justify-between gap-2"><div className="flex items-center gap-2"><Users size={18} className="text-[#997100]" /><h2 className="font-bold">Reclutadores de tu empresa</h2></div>
      {pendientes > 0 && <span className="insignia bg-[#F6F0B3] text-[#654B00]">{pendientes} por aprobar</span>}</div>
    <p className="mt-2 text-xs leading-5 text-slate-500">Quien se registra con el RFC de tu empresa queda pendiente hasta que un reclutador aprobado lo acepte. Solo entonces puede publicar.</p>
    {sinPermiso ? <p className="mt-3 rounded-xl bg-[#F6F0B3]/55 p-3 text-sm text-[#4B380D] dark:bg-[#514324]/40 dark:text-[#F6F0B3]">Tu cuenta todavía está pendiente: un reclutador aprobado de tu empresa debe aceptarte. Cuando lo haga, cierra sesión y vuelve a entrar.</p>
      : !lista ? <p className="mt-3 text-sm text-slate-500">Cargando…</p>
        : <ul className="mt-3 divide-y divide-slate-100 dark:divide-slate-800">{lista.map(r => <li key={r.usuarioId} className="flex flex-wrap items-center justify-between gap-2 py-3">
          <div className="min-w-0"><p className="break-words text-sm font-semibold">{r.nombreContacto}{r.usuarioId === sesion?.idUsuario && <span className="font-normal text-slate-400"> (tú)</span>}</p><p className="break-all text-xs text-slate-500">{r.email}</p></div>
          {r.aprobadoEmpresa
            ? <span className="inline-flex items-center gap-1 text-xs font-medium text-emerald-700 dark:text-emerald-400"><CheckCircle2 size={14} /> Aprobado</span>
            : <button type="button" className="boton-principal !min-h-9 !text-xs" disabled={ocupado !== null} onClick={() => void aprobar(r)}><UserCheck size={14} /> {ocupado === r.usuarioId ? 'Aprobando…' : 'Aprobar'}</button>}
        </li>)}</ul>}
  </section>;
}
