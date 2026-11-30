/**
 * NexTalent — VerificacionCorreo
 * HU-01.01 c3: pantalla del enlace que llega por correo (/verificar-correo?token=...).
 * Funciona con o sin sesión. Si el enlace venció (24 h) o no es válido, permite pedir uno nuevo.
 */
import { useEffect, useRef, useState, type FormEvent } from 'react';
import { CheckCircle2, Clock, MailWarning } from 'lucide-react';
import { reenviarVerificacion, verificarCorreo, type ResultadoVerificacion } from '../api/autenticacion';
import { mensajeDeError } from '../api/cliente';

const TEXTOS: Record<ResultadoVerificacion, { titulo: string; detalle: string }> = {
  verificado: { titulo: 'Correo verificado', detalle: 'Listo: confirmamos que este correo es tuyo.' },
  usado: { titulo: 'Este enlace ya se usó', detalle: 'Tu correo ya estaba verificado. No tienes que hacer nada más.' },
  expirado: { titulo: 'El enlace venció', detalle: 'Los enlaces duran 24 horas. Escribe tu correo y te mandamos uno nuevo.' },
  invalido: { titulo: 'El enlace no es válido', detalle: 'Puede que se haya copiado incompleto. Escribe tu correo y te mandamos uno nuevo.' },
};

export default function VerificacionCorreo({ alContinuar }: { alContinuar: () => void }) {
  const [resultado, establecerResultado] = useState<ResultadoVerificacion | null>(null);
  const [error, establecerError] = useState<string | null>(null);
  const [correo, establecerCorreo] = useState('');
  const [reenviado, establecerReenviado] = useState(false);
  const [enviando, establecerEnviando] = useState(false);
  // StrictMode monta dos veces en desarrollo; el token solo se debe canjear una vez.
  const pedido = useRef(false);

  useEffect(() => {
    if (pedido.current) return;
    pedido.current = true;
    const token = new URLSearchParams(window.location.search).get('token');
    if (!token) { establecerResultado('invalido'); return; }
    verificarCorreo(token).then(establecerResultado).catch(falla => establecerError(mensajeDeError(falla)));
  }, []);

  const reenviar = async (evento: FormEvent) => {
    evento.preventDefault();
    establecerEnviando(true);
    try { await reenviarVerificacion(correo.trim()); establecerReenviado(true); }
    catch (falla) { establecerError(mensajeDeError(falla)); }
    finally { establecerEnviando(false); }
  };

  const textos = resultado ? TEXTOS[resultado] : null;
  const exito = resultado === 'verificado' || resultado === 'usado';
  const Icono = exito ? CheckCircle2 : resultado === 'expirado' ? Clock : MailWarning;

  return <main className="flex min-h-screen items-center justify-center bg-[#FFFDF5] px-4 py-10 dark:bg-[#1E1A12]">
    <div className="panel w-full max-w-md p-6 text-center sm:p-8">
      <img src="/nextalent-logo.webp" width="56" height="44" className="mx-auto h-14 w-14 object-contain" alt="NexTalent" />
      {!textos && !error && <p className="mt-6 text-sm text-slate-500" role="status">Verificando tu correo…</p>}
      {error && <p className="mt-6 text-sm text-red-700 dark:text-red-300" role="alert">{error}</p>}
      {textos && <div role="status">
        <Icono size={40} className={`mx-auto mt-6 ${exito ? 'text-emerald-600' : 'text-[#806000] dark:text-[#D4AF36]'}`} />
        <h1 className="mt-3 text-xl font-extrabold">{textos.titulo}</h1>
        <p className="mt-2 text-sm leading-6 text-slate-500 dark:text-slate-300">{textos.detalle}</p>
      </div>}
      {textos && !exito && (reenviado
        ? <p className="mt-5 rounded-xl bg-[#F6F0B3]/55 p-3 text-sm text-[#4B380D] dark:bg-[#514324]/40 dark:text-[#F6F0B3]" role="status">Si el correo tiene una cuenta sin verificar, te llegará un enlace nuevo válido por 24 horas.</p>
        : <form className="mt-5 space-y-3 text-left" onSubmit={reenviar}>
          <label className="block"><span className="etiqueta-campo">Correo de tu cuenta</span><input type="email" required className="campo" value={correo} onChange={e => establecerCorreo(e.target.value)} autoComplete="email" /></label>
          <button type="submit" className="boton-secundario w-full" disabled={enviando}>{enviando ? 'Enviando…' : 'Mandarme un enlace nuevo'}</button>
        </form>)}
      <button type="button" className="boton-principal mt-6 w-full" onClick={alContinuar}>Ir a NexTalent</button>
    </div>
  </main>;
}
