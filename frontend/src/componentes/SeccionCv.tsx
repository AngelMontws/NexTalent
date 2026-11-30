/**
 * NexTalent — SeccionCv
 * HU-02.02: el candidato sube su CV en PDF (máx. 2 MB). Se guarda en Identidad y lo abre el reclutador.
 * Se usa en «Mi cuenta» y al confirmar una postulación.
 */
import { useRef, useState } from 'react';
import { Eye, FileText, Trash2, UploadCloud } from 'lucide-react';
import { mensajeDeError } from '../api/cliente';
import { abrirCv, quitarCv, subirCv, TAMANO_MAXIMO_CV } from '../api/perfil';

export default function SeccionCv({ tieneCv, alCambiar, compacta = false }: { tieneCv: boolean; alCambiar: (tiene: boolean) => void; compacta?: boolean }) {
  const entrada = useRef<HTMLInputElement>(null);
  const [error, establecerError] = useState('');
  const [ocupado, establecerOcupado] = useState(false);

  const elegir = async (archivo: File | undefined) => {
    establecerError('');
    if (!archivo) return;
    // Mismo filtro que el servidor (que además revisa que el contenido sea PDF).
    if (archivo.size > TAMANO_MAXIMO_CV) { establecerError('El CV pesa más de 2 MB. Reduce su tamaño e inténtalo otra vez.'); return; }
    if (archivo.type && archivo.type !== 'application/pdf') { establecerError('Solo se aceptan archivos PDF.'); return; }
    establecerOcupado(true);
    try { await subirCv(archivo); alCambiar(true); }
    catch (falla) { establecerError(mensajeDeError(falla)); }
    finally { establecerOcupado(false); if (entrada.current) entrada.current.value = ''; }
  };
  const ejecutar = async (accion: () => Promise<void>, despues?: () => void) => {
    establecerError(''); establecerOcupado(true);
    try { await accion(); despues?.(); } catch (falla) { establecerError(mensajeDeError(falla)); } finally { establecerOcupado(false); }
  };

  return <div className={compacta ? '' : 'panel min-w-0 p-5 sm:p-7'}>
    {!compacta && <><h2 className="text-lg font-bold">Currículum (CV)</h2><p className="mt-1 text-xs text-slate-500 dark:text-slate-300">PDF de máximo 2 MB. Lo verán los reclutadores de las vacantes a las que te postules.</p></>}
    <input ref={entrada} type="file" accept="application/pdf,.pdf" className="sr-only" aria-label="Subir CV en PDF" onChange={evento => void elegir(evento.target.files?.[0])} />
    <div className={`${compacta ? '' : 'mt-4 '}flex flex-wrap items-center justify-between gap-3 rounded-xl border border-dashed border-[#DDCEA3] p-3 dark:border-[#594623]`}>
      <span className="flex min-w-0 items-center gap-2 text-sm"><FileText size={18} className="shrink-0 text-[#806000] dark:text-[#D4AF36]" />{tieneCv ? <strong>Tu CV está cargado</strong> : <span className="text-slate-500">Aún no has subido tu CV</span>}</span>
      <span className="flex flex-wrap gap-2">
        {tieneCv && <button type="button" className="boton-discreto !min-h-9 !px-2 !text-xs" disabled={ocupado} onClick={() => void ejecutar(() => abrirCv())}><Eye size={14} /> Ver</button>}
        <button type="button" className="boton-secundario !min-h-9 !text-xs" disabled={ocupado} onClick={() => entrada.current?.click()}><UploadCloud size={14} /> {ocupado ? 'Subiendo…' : tieneCv ? 'Reemplazar' : 'Subir PDF'}</button>
        {tieneCv && !compacta && <button type="button" className="boton-discreto !min-h-9 !px-2 !text-xs" disabled={ocupado} aria-label="Quitar CV" onClick={() => void ejecutar(quitarCv, () => alCambiar(false))}><Trash2 size={14} /></button>}
      </span>
    </div>
    {error && <p role="alert" className="mt-2 text-xs font-semibold text-red-600">{error}</p>}
  </div>;
}
