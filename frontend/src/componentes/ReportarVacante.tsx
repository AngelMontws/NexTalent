/**
 * NexTalent — ReportarVacante
 * HU-08.02: el candidato reporta una vacante sospechosa (pide dinero, falsa, discriminatoria u otro).
 * Con 3 reportes de personas distintas la vacante se oculta hasta que un administrador la revise.
 */
import { useState } from 'react';
import { Flag } from 'lucide-react';
import { MOTIVOS_REPORTE, reportarVacante, type MotivoReporte } from '../api/vacantes';
import { mensajeDeError } from '../api/cliente';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import VentanaModal from './VentanaModal';

const DETALLE_MAXIMO = 500;

export default function ReportarVacante({ idVacante, titulo }: { idVacante: string; titulo: string }) {
  const { notificar } = usarAplicacion();
  const [abierto, establecerAbierto] = useState(false);
  const [motivo, establecerMotivo] = useState<MotivoReporte>('PideDinero');
  const [detalle, establecerDetalle] = useState('');
  const [enviando, establecerEnviando] = useState(false);

  const enviar = async () => {
    establecerEnviando(true);
    try {
      await reportarVacante(idVacante, motivo, detalle);
      notificar('Gracias. Recibimos tu reporte y un administrador lo revisará.');
      establecerAbierto(false);
    } catch (error) { notificar(mensajeDeError(error)); }
    finally { establecerEnviando(false); }
  };

  return <>
    <button type="button" className="mx-auto mt-3 flex items-center gap-1 text-xs font-semibold text-slate-500 underline-offset-2 hover:text-red-700 hover:underline dark:text-slate-400" onClick={() => { establecerDetalle(''); establecerAbierto(true); }}><Flag size={13} /> Reportar vacante</button>
    {abierto && <VentanaModal titulo="Reportar vacante" narrow onClose={() => establecerAbierto(false)}>
      <div className="space-y-4">
        <p className="text-sm leading-6">¿Algo no está bien con <strong>«{titulo}»</strong>? Tu reporte es anónimo para la empresa. Si varias personas la reportan, la ocultamos mientras la revisamos.</p>
        <fieldset className="space-y-2"><legend className="etiqueta-campo">Motivo *</legend>
          {(Object.keys(MOTIVOS_REPORTE) as MotivoReporte[]).map(clave => <label key={clave} className="flex min-h-10 cursor-pointer items-center gap-2 rounded-lg px-2 hover:bg-slate-50 dark:hover:bg-slate-800"><input type="radio" name="motivo-reporte" className="h-4 w-4 accent-[#CD9901]" checked={motivo === clave} onChange={() => establecerMotivo(clave)} /><span className="text-sm">{MOTIVOS_REPORTE[clave]}</span></label>)}
        </fieldset>
        <label className="block"><span className="etiqueta-campo">Detalle (opcional)</span><textarea className="campo min-h-20" maxLength={DETALLE_MAXIMO} value={detalle} onChange={e => establecerDetalle(e.target.value)} placeholder="Ej.: Me pidieron $500 para «reservar» la entrevista." /></label>
        <div className="flex flex-wrap justify-end gap-2">
          <button type="button" className="boton-secundario" onClick={() => establecerAbierto(false)}>Cancelar</button>
          <button type="button" className="boton-principal" disabled={enviando} onClick={() => void enviar()}>{enviando ? 'Enviando…' : 'Enviar reporte'}</button>
        </div>
      </div>
    </VentanaModal>}
  </>;
}
