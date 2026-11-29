/**
 * NexTalent — CorreosSimulados
 * SOLO DESARROLLO: en local no se manda correo real; aquí se leen los que «recibió» la cuenta
 * (por ejemplo, el enlace de verificación de HU-01.01 c3). Los enlaces se pueden abrir.
 */
import { Fragment, useState } from 'react';
import { Mail } from 'lucide-react';
import { mensajeDeError } from '../api/cliente';
import { correosSimulados, SIMULADOR, type CorreoSimulado } from '../api/whatsapp';

const URL = /(https?:\/\/\S+)/g;

/** Convierte las URL del texto en enlaces. */
const conEnlaces = (texto: string) => texto.split(URL).map((parte, i) => i % 2 === 1
  ? <a key={i} href={parte} className="break-all font-semibold text-[#956B00] underline dark:text-[#F6F0B3]">{parte}</a>
  : <Fragment key={i}>{parte}</Fragment>);

export default function CorreosSimulados() {
  const [correos, establecerCorreos] = useState<CorreoSimulado[] | null>(null);
  const [error, establecerError] = useState<string | null>(null);
  if (!SIMULADOR) return null;

  const cargar = async () => {
    establecerError(null);
    try { establecerCorreos(await correosSimulados()); } catch (falla) { establecerError(mensajeDeError(falla)); }
  };

  return <section className="panel p-5 sm:p-6">
    <div className="flex flex-wrap items-center justify-between gap-2"><div className="flex items-center gap-2"><Mail size={18} className="text-[#997100]" /><h2 className="font-bold">Correos recibidos (simulador)</h2></div>
      <button type="button" className="boton-discreto !min-h-9 !text-xs" onClick={() => void cargar()}>{correos ? 'Actualizar' : 'Ver correos'}</button></div>
    <p className="mt-2 text-xs leading-5 text-slate-500">Solo en desarrollo: en local el correo no sale a internet. Aquí aparece, por ejemplo, el enlace para verificar tu cuenta.</p>
    {error && <p className="mt-3 text-sm text-red-700 dark:text-red-300">{error}</p>}
    {correos && (correos.length === 0
      ? <p className="mt-3 text-sm text-slate-500">No hay correos para esta cuenta desde que se encendió Notificaciones.</p>
      : <ul className="mt-3 space-y-3">{correos.map(c => <li key={c.id} className="rounded-xl border border-slate-200 p-3 text-sm dark:border-slate-700">
        <p className="font-semibold">{c.asunto}</p>
        <p className="text-xs text-slate-400">{new Date(c.enviadoEn).toLocaleString('es-MX')}</p>
        <p className="mt-2 whitespace-pre-wrap break-words text-xs leading-5 text-slate-600 dark:text-slate-300">{conEnlaces(c.texto)}</p>
      </li>)}</ul>)}
  </section>;
}
