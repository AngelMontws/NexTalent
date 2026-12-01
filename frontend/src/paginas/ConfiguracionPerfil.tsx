/**
 * NexTalent — ConfiguracionPerfil
 * Permite editar la información y la fotografía del candidato o reclutador.
 * Los nombres propios están en español; React, HTML y Tailwind mantienen su sintaxis oficial.
 */
import { useEffect, useState, type FormEvent } from 'react';
import { ImagePlus, LockKeyhole, Plus, Save, Send, Trash2, UserRound, X } from 'lucide-react';
import { mensajeDeError } from '../api/cliente';
import * as apiVacantes from '../api/vacantes';
import { comprimirFoto, validarArchivoFoto } from '../api/fotoPerfil';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import VinculacionWhatsapp from '../componentes/VinculacionWhatsapp';
import ReclutadoresEmpresa from '../componentes/ReclutadoresEmpresa';
import CorreosSimulados from '../componentes/CorreosSimulados';
import SeccionCv from '../componentes/SeccionCv';
import { validarEnlaceEmpresa } from '../datos';
import type { Habilidad, NivelHabilidad, RolUsuario, PerfilUsuario, PreferenciasReclutador } from '../tipos';

const MAXIMO_HABILIDADES = 20;
const NIVELES: NivelHabilidad[] = ['Básico', 'Intermedio', 'Avanzado'];

/** Establece la estructura de datos de FormularioCandidato. */
type FormularioCandidato = { nombrePila: string; apellidoPaterno: string; apellidoMaterno: string; edad: string; titulo: string; curp: string; calle: string; numeroExterior: string; colonia: string; municipio: string; entidadFederativa: string; codigoPostal: string; celular: string; correo: string; aceptaWhatsapp: boolean; };
/** Ejecuta la operación obtenerFormularioCandidato dentro del frontend. */
const obtenerFormularioCandidato = (elemento: PerfilUsuario): FormularioCandidato => ({ nombrePila: elemento.nombrePila || elemento.nombre.split(' ')[0] || '', apellidoPaterno: elemento.apellidoPaterno || elemento.nombre.split(' ')[1] || '', apellidoMaterno: elemento.apellidoMaterno || elemento.nombre.split(' ')[2] || '', edad: elemento.edad || '', titulo: elemento.titulo || '', curp: elemento.curp || '', calle: elemento.calle || '', numeroExterior: elemento.numeroExterior || '', colonia: elemento.colonia || '', municipio: elemento.municipio || '', entidadFederativa: elemento.entidadFederativa || '', codigoPostal: elemento.codigoPostal || '', celular: elemento.celular || '', correo: elemento.correo || '', aceptaWhatsapp: elemento.aceptaWhatsapp });
/** Define el orden y las etiquetas del formulario del candidato. */
const CAMPOS_CANDIDATO: { clave: keyof FormularioCandidato, etiqueta: string, tipo?: string, ejemplo?: string, anchoCompleto?: boolean ;}[] = [
  { clave: 'nombrePila', etiqueta: 'Nombre(s)', ejemplo: 'Nombre completo' }, { clave: 'apellidoPaterno', etiqueta: 'Apellido paterno' }, { clave: 'apellidoMaterno', etiqueta: 'Apellido materno' }, { clave: 'edad', etiqueta: 'Edad', tipo: 'number', ejemplo: '18' }, { clave: 'titulo', etiqueta: 'Ocupación', ejemplo: 'Ej. Estudiante, ingeniero', anchoCompleto: true }, { clave: 'curp', etiqueta: 'CURP', ejemplo: '18 caracteres' }, { clave: 'calle', etiqueta: 'Calle', anchoCompleto: true }, { clave: 'numeroExterior', etiqueta: 'Número exterior' }, { clave: 'colonia', etiqueta: 'Colonia' }, { clave: 'municipio', etiqueta: 'Municipio / alcaldía' }, { clave: 'entidadFederativa', etiqueta: 'Estado' }, { clave: 'codigoPostal', etiqueta: 'Código postal', ejemplo: '5 dígitos' }, { clave: 'correo', etiqueta: 'Correo electrónico', tipo: 'correo', anchoCompleto: true }
];
/** Valida tamaño y formato de la foto, la comprime a 256 px y la guarda en el servidor al elegirla. */
function EditorFotografia({ nombre: nombre, fotografia: fotografia, alCambiarFotografia: alCambiarFotografia }: { nombre: string, fotografia?: string, alCambiarFotografia: (valor: string) => Promise<boolean> ;}) {
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [error, establecerError] = useState('');
  const [subiendo, establecerSubiendo] = useState(false);
  /** Valida, comprime y guarda la foto elegida. */
  const actualizar = async (entrada: HTMLInputElement) => {
    const elemento = entrada.files?.[0];
    entrada.value = '';
    if (!elemento) return;
    const motivo = validarArchivoFoto(elemento);
    if (motivo) { establecerError(motivo); return; }
    establecerError(''); establecerSubiendo(true);
    try {
      await alCambiarFotografia(await comprimirFoto(elemento));
    } catch (problema) {
      establecerError(problema instanceof Error ? problema.message : 'No se pudo procesar la imagen.');
    } finally {
      establecerSubiendo(false);
    }
  };
  const quitar = async () => { establecerSubiendo(true); try { await alCambiarFotografia(''); } finally { establecerSubiendo(false); } };
  // Vista: organiza los elementos que la persona puede consultar o utilizar.
  return <div className="flex flex-col gap-4 sm:flex-row sm:items-center"><div className="grid h-24 w-24 flex-none place-items-center overflow-hidden rounded-3xl border border-[#DDCEA3] bg-[#F6F0B3] text-3xl font-extrabold text-[#6B4E00]">{fotografia ? <img src={fotografia} alt="Foto de perfil" className="h-full w-full object-cover" /> : nombre.trim().charAt(0).toUpperCase() || <UserRound />}</div><div className="min-w-0 flex-1"><p className="text-base font-bold">Personaliza tu fotografía</p><p className="mt-1 text-xs leading-5 text-slate-500 dark:text-slate-300">JPG, PNG o WebP · máximo 300 KB. Se guarda en tu cuenta al elegirla.</p><div className="mt-3 flex flex-wrap gap-2"><label className={`boton-secundario cursor-pointer ${subiendo ? 'pointer-events-none opacity-60' : ''}`}><ImagePlus size={16} /> {subiendo ? 'Guardando…' : 'Elegir foto'}<input type="file" accept="image/png,image/jpeg,image/webp" className="sr-only" disabled={subiendo} onChange={evento => void actualizar(evento.currentTarget)} /></label>{fotografia && <button className="boton-discreto" type="button" disabled={subiendo} onClick={() => void quitar()}><X size={16} /> Quitar foto</button>}</div>{error && <p role="alert" className="mt-2 text-xs text-red-600">{error}</p>}</div></div>;
}
/** Presenta los campos editables y las preferencias de comunicación. */
export default function ConfiguracionPerfil({ rol: rol }: { rol: RolUsuario ;}) {
  const { perfil, guardarPerfil, actualizarPerfil, preferenciasReclutador, actualizarPreferenciasReclutador, catalogoHabilidades, categoriasHabilidades, notificar, recargarPerfil, cambiarFoto } = usarAplicacion();
  // HU-02.01: habilidades del catálogo con nivel obligatorio, máximo 20.
  const [habilidades, establecerHabilidades] = useState<Habilidad[]>(perfil.habilidades);
  const [habilidadNueva, establecerHabilidadNueva] = useState('');
  const [nivelNuevo, establecerNivelNuevo] = useState<NivelHabilidad>('Básico');
  const [errorHabilidad, establecerErrorHabilidad] = useState('');
  // HU-02.01 criterio 4: si no está en el catálogo, se puede proponer; queda pendiente de un administrador.
  const [propuesta, establecerPropuesta] = useState<{ nombre: string; categoria: string } | null>(null);
  const [enviandoPropuesta, establecerEnviandoPropuesta] = useState(false);
  const [misPropuestas, establecerMisPropuestas] = useState<apiVacantes.PropuestaHabilidad[]>([]);
  useEffect(() => {
    if (rol !== 'candidato') return;
    apiVacantes.misPropuestas().then(establecerMisPropuestas).catch(() => { /* Sin propuestas que mostrar. */ });
  }, [rol, catalogoHabilidades]);
  const enviarPropuesta = async () => {
    if (!propuesta) return;
    establecerEnviandoPropuesta(true); establecerErrorHabilidad('');
    try {
      const creada = await apiVacantes.proponerHabilidad(propuesta.nombre, propuesta.categoria);
      establecerMisPropuestas(lista => [...lista.filter(x => x.id !== creada.id), creada]);
      establecerPropuesta(null); establecerHabilidadNueva('');
      notificar(`Propusiste «${creada.nombre}». Podrás agregarla cuando un administrador la apruebe.`);
    } catch (error) { establecerErrorHabilidad(mensajeDeError(error)); }
    finally { establecerEnviandoPropuesta(false); }
  };
  const disponibles = catalogoHabilidades.filter(nombre => !habilidades.some(h => h.nombre === nombre));
  const agregarHabilidad = () => {
    establecerErrorHabilidad('');
    const nombre = catalogoHabilidades.find(c => c.toLowerCase() === habilidadNueva.trim().toLowerCase());
    if (habilidades.length >= MAXIMO_HABILIDADES) { establecerErrorHabilidad(`Ya tienes ${MAXIMO_HABILIDADES} habilidades: quita una para agregar otra.`); return; }
    if (!nombre) { establecerPropuesta({ nombre: habilidadNueva.trim().replace(/\s+/g, ' '), categoria: '' }); return; }
    if (habilidades.some(h => h.nombre === nombre)) { establecerErrorHabilidad('Ya tienes esa habilidad.'); return; }
    establecerHabilidades(lista => [...lista, { nombre, nivel: nivelNuevo }]);
    establecerHabilidadNueva(''); establecerNivelNuevo('Básico');
  };
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [candidato, establecerCandidato] = useState<FormularioCandidato>(() => obtenerFormularioCandidato(perfil));
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [reclutador, establecerReclutador] = useState<PreferenciasReclutador>(preferenciasReclutador);
  // La foto se guarda en Identidad en cuanto se elige; aquí solo se muestra la vigente.
  const fotografia = rol === 'candidato' ? perfil.datosFotografia || '' : preferenciasReclutador.datosFotografia || '';
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [error, establecerError] = useState('');
  const [guardando, establecerGuardando] = useState(false);
  // Cuando llega (o se guarda) el perfil de Identidad, el formulario muestra esos datos.
  useEffect(() => { establecerCandidato(obtenerFormularioCandidato(perfil)); establecerHabilidades(perfil.habilidades); }, [perfil]);
  useEffect(() => { establecerReclutador(preferenciasReclutador); }, [preferenciasReclutador]);
  /** Actualiza el dato elegido del formulario en memoria. */
  const actualizar = (clave: keyof FormularioCandidato, val: string | boolean) => establecerCandidato(elemento => ({ ...elemento, [clave]: val }));
  /** Ejecuta la operación enviarFormulario dentro del frontend. */
  const enviarFormulario = async (evento: FormEvent) => {
    evento.preventDefault(); establecerError('');
    if (rol === 'candidato') {
      if (!candidato.nombrePila.trim() || !candidato.apellidoPaterno.trim()) { establecerError('Completa tu nombre y tu apellido paterno.'); return ;}
      if (candidato.edad && (+candidato.edad < 18 || +candidato.edad > 99)) { establecerError('La edad debe estar entre 18 y 99 años.'); return ;}
      if (candidato.curp && !/^[A-Z]{4}\d{6}[HM][A-Z]{5}[A-Z\d]\d$/i.test(candidato.curp)) { establecerError('Revisa los 18 caracteres de la CURP.'); return ;}
      if (candidato.codigoPostal && !/^\d{5}$/.test(candidato.codigoPostal)) { establecerError('El código postal debe tener 5 dígitos.'); return ;}
      if (!/^\S+@\S+\.\S+$/.test(candidato.correo)) { establecerError('Introduce un correo electrónico válido.'); return ;}
      let listaHabilidades = habilidades;
      if (habilidadNueva.trim()) {
        const coincidente = catalogoHabilidades.find(c => c.toLowerCase() === habilidadNueva.trim().toLowerCase());
        if (coincidente && !habilidades.some(h => h.nombre === coincidente) && habilidades.length < MAXIMO_HABILIDADES) {
          listaHabilidades = [...habilidades, { nombre: coincidente, nivel: nivelNuevo }];
          establecerHabilidades(listaHabilidades);
          establecerHabilidadNueva('');
        }
      }
      const { celular: _celular, ...datos } = candidato;
      establecerGuardando(true);
      try {
        await guardarPerfil({ ...datos, habilidades: listaHabilidades, nombre: [candidato.nombrePila, candidato.apellidoPaterno, candidato.apellidoMaterno].join(' ').replace(/\s+/g, ' ').trim(), ubicacion: [candidato.municipio, candidato.entidadFederativa].filter(Boolean).join(', ') || perfil.ubicacion });
      } finally {
        establecerGuardando(false);
      }
    } else {
      if (!reclutador.nombreContacto.trim() || !reclutador.empresa.trim()) { establecerError('Escribe tu nombre y empresa.'); return ;}
      if (reclutador.celular.replace(/\s/g, '') && !/^\d{10}$/.test(reclutador.celular.replace(/\s/g, ''))) { establecerError('El teléfono celular debe tener 10 dígitos.'); return ;}
      if (!/^\S+@\S+\.\S+$/.test(reclutador.correo)) { establecerError('Escribe un correo válido.'); return ;}
      if (reclutador.sitioWeb?.trim() && (!/^https:\/\//i.test(reclutador.sitioWeb.trim()) || !validarEnlaceEmpresa(reclutador.sitioWeb))) {
        establecerError('Escribe la página web completa de la empresa, empezando por https://'); return;
      }
      establecerGuardando(true);
      try {
        await actualizarPreferenciasReclutador({ ...reclutador, sitioWeb: reclutador.sitioWeb?.trim() || '', celular: reclutador.celular.replace(/\s/g, '') });
      } finally {
        establecerGuardando(false);
      }
    }
  };
  // Vista: organiza los elementos que la persona puede consultar o utilizar.
  return <div className="mx-auto max-w-[940px] min-w-0 space-y-6">
    <div><p className="text-xs font-extrabold uppercase tracking-[.2em] text-[#806000] dark:text-[#D4AF36]">Configuración</p><h1 className="mt-2 text-2xl font-extrabold tracking-tight sm:text-3xl">Personalización de cuenta</h1><p className="mt-2 text-sm leading-6 text-slate-500 dark:text-slate-300">Actualiza tu foto, datos y preferencias. Tus datos y tu foto se guardan en tu cuenta.</p></div>
    <form onSubmit={evento => void enviarFormulario(evento)} noValidate className="space-y-5">
      <section className="panel min-w-0 p-5 sm:p-7"><h2 className="mb-5 text-lg font-bold">Foto de perfil</h2><EditorFotografia nombre={rol === 'candidato' ? candidato.nombrePila : reclutador.nombreContacto} fotografia={fotografia} alCambiarFotografia={cambiarFoto} /></section>
      {rol === 'candidato' ? <section className="panel min-w-0 p-5 sm:p-7"><div className="mb-6"><h2 className="text-lg font-bold">Información personal</h2><p className="mt-1 text-xs text-slate-500 dark:text-slate-300">Completa o actualiza tus datos personales.</p></div><div className="grid min-w-0 grid-cols-1 gap-x-5 gap-y-5 sm:grid-cols-2">{CAMPOS_CANDIDATO.map(elemento => <label key={elemento.clave} className={`block min-w-0 ${elemento.anchoCompleto ? 'sm:col-span-2' : ''}`}><span className="etiqueta-campo">{elemento.etiqueta}</span><input className="campo" type={elemento.tipo || 'text'} value={String(candidato[elemento.clave] ?? '')} onChange={evento => actualizar(elemento.clave, elemento.clave === 'curp' ? evento.target.value.toUpperCase() : evento.target.value)} placeholder={elemento.ejemplo || elemento.etiqueta} maxLength={elemento.clave === 'curp' ? 18 : elemento.clave === 'codigoPostal' ? 5 : undefined} readOnly={elemento.clave === 'correo'} title={elemento.clave === 'correo' ? 'Es el correo de tu cuenta; no se puede cambiar aquí.' : undefined} /></label>)}</div></section>
        : <section className="panel min-w-0 p-5 sm:p-7"><h2 className="mb-5 text-lg font-bold">Información del reclutador</h2><div className="grid min-w-0 gap-5 sm:grid-cols-2"><label className="block sm:col-span-2"><span className="etiqueta-campo">Tu nombre</span><input className="campo" required value={reclutador.nombreContacto} onChange={evento => establecerReclutador(elemento => ({ ...elemento, nombreContacto: evento.target.value }))} /></label><label className="block sm:col-span-2"><span className="etiqueta-campo">Empresa</span><input className="campo" required value={reclutador.empresa} onChange={evento => establecerReclutador(elemento => ({ ...elemento, empresa: evento.target.value }))} /></label><label className="block sm:col-span-2"><span className="etiqueta-campo">Página web de la empresa (opcional)</span><input type="url" className="campo" placeholder="https://www.miempresa.com" value={reclutador.sitioWeb || ''} onChange={evento => establecerReclutador(anterior => ({ ...anterior, sitioWeb: evento.target.value }))} /><span className="mt-1 block text-xs text-slate-500">El candidato podrá abrir este enlace al hacer clic en el nombre de la empresa.</span></label><label><span className="etiqueta-campo">Correo de contacto</span><input type="email" className="campo" readOnly title="Es el correo de tu cuenta; no se puede cambiar aquí." value={reclutador.correo} /></label><label><span className="etiqueta-campo">Teléfono celular</span><input type="tel" inputMode="numeric" maxLength={10} className="campo" placeholder="10 dígitos" value={reclutador.celular} onChange={evento => establecerReclutador(elemento => ({ ...elemento, celular: evento.target.value }))} /></label></div></section>}
      {rol === 'candidato' && <section className="panel min-w-0 p-5 sm:p-7"><h2 className="text-lg font-bold">Habilidades</h2><p className="mt-1 text-xs text-slate-500 dark:text-slate-300">Elige del catálogo y su nivel (máximo {MAXIMO_HABILIDADES}). Si no encuentras una, escríbela y propónla. Con ellas se calcula tu % de coincidencia con cada vacante.</p>
        <div className="mt-4 grid grid-cols-1 gap-2 sm:grid-cols-[minmax(0,1fr)_150px_auto]"><input className="campo" list="catalogo-habilidades" aria-label="Habilidad" placeholder="Escribe al menos 2 letras" value={habilidadNueva} onChange={evento => establecerHabilidadNueva(evento.target.value)} onKeyDown={evento => { if (evento.key === 'Enter') { evento.preventDefault(); agregarHabilidad(); } }} /><datalist id="catalogo-habilidades">{(habilidadNueva.trim().length >= 2 ? disponibles.filter(n => n.toLowerCase().includes(habilidadNueva.trim().toLowerCase())) : []).map(n => <option key={n} value={n} />)}</datalist><select aria-label="Nivel" className="campo" value={nivelNuevo} onChange={evento => establecerNivelNuevo(evento.target.value as NivelHabilidad)}>{NIVELES.map(n => <option key={n}>{n}</option>)}</select><button type="button" className="boton-secundario" onClick={agregarHabilidad} disabled={!habilidadNueva.trim()}><Plus size={16} /> Añadir</button></div>
        {errorHabilidad && <p role="alert" className="mt-2 text-xs text-red-600">{errorHabilidad}</p>}
        {propuesta && <div className="mt-3 rounded-xl border border-[#E6D9AE] bg-[#F6F0B3]/40 p-4 dark:border-[#594623] dark:bg-[#514324]/30"><p className="text-sm"><strong>«{propuesta.nombre}»</strong> no está en el catálogo. ¿Quieres proponerla? Un administrador la revisará y, si la aprueba, podrás agregarla.</p><div className="mt-3 grid gap-2 sm:grid-cols-[minmax(0,1fr)_auto_auto]"><input className="campo" list="categorias-propuesta" aria-label="Categoría (opcional)" placeholder="Categoría (opcional)" maxLength={60} value={propuesta.categoria} onChange={evento => establecerPropuesta({ ...propuesta, categoria: evento.target.value })} /><datalist id="categorias-propuesta">{categoriasHabilidades.map(c => <option key={c} value={c} />)}</datalist><button type="button" className="boton-secundario" onClick={() => establecerPropuesta(null)}>Cancelar</button><button type="button" className="boton-principal" disabled={enviandoPropuesta} onClick={() => void enviarPropuesta()}><Send size={15} /> {enviandoPropuesta ? 'Enviando…' : 'Proponer'}</button></div></div>}
        {habilidades.length ? <ul className="mt-4 space-y-2">{habilidades.map(h => <li key={h.nombre} className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-200 px-3 py-2 dark:border-slate-700"><span className="text-sm font-semibold">{h.nombre}</span><span className="flex items-center gap-2"><select aria-label={`Nivel de ${h.nombre}`} className="campo !min-h-9 !w-36 !py-1 text-sm" value={h.nivel} onChange={evento => establecerHabilidades(lista => lista.map(x => x.nombre === h.nombre ? { ...x, nivel: evento.target.value as NivelHabilidad } : x))}>{NIVELES.map(n => <option key={n}>{n}</option>)}</select><button type="button" className="boton-discreto !min-h-9 !w-9 !p-2" aria-label={`Quitar ${h.nombre}`} onClick={() => establecerHabilidades(lista => lista.filter(x => x.nombre !== h.nombre))}><Trash2 size={15} /></button></span></li>)}</ul> : <p className="mt-4 text-xs text-slate-400">Aún no tienes habilidades.</p>}
        <p className="mt-3 text-right text-xs text-slate-400">{habilidades.length}/{MAXIMO_HABILIDADES} · se guardan con «Guardar cambios»</p>
        {misPropuestas.length > 0 && <div className="mt-4 border-t border-slate-100 pt-4 dark:border-slate-800"><h3 className="text-sm font-bold">Tus propuestas</h3><ul className="mt-2 flex flex-wrap gap-2">{misPropuestas.map(x => <li key={x.id} className={`insignia ${x.estado === 'Aprobada' ? 'bg-emerald-50 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-300' : x.estado === 'Rechazada' ? 'bg-rose-50 text-rose-700 dark:bg-rose-950 dark:text-rose-300' : 'bg-[#FEF9DF] text-[#745500] dark:bg-[#514324] dark:text-[#F6F0B3]'}`}>{x.nombre} · {x.estado === 'Aprobada' ? 'aprobada: ya puedes agregarla' : x.estado === 'Rechazada' ? 'no aceptada' : 'en revisión'}</li>)}</ul></div>}
      </section>}
      {rol === 'candidato' && <SeccionCv tieneCv={!!perfil.tieneCv} alCambiar={() => void recargarPerfil()} />}
      <VinculacionWhatsapp rol={rol} celularInicial={rol === 'candidato' ? candidato.celular : reclutador.celular}
        alVincular={celular => rol === 'candidato'
          ? actualizarPerfil({ aceptaWhatsapp: true })
          : void actualizarPreferenciasReclutador({ aceptaWhatsapp: true, celular })} />
      {rol === 'reclutador' && <ReclutadoresEmpresa />}
      <CorreosSimulados />
      <div className="flex flex-wrap items-start justify-between gap-4"><div className="flex max-w-lg items-start gap-2 text-xs leading-5 text-slate-500 dark:text-slate-300"><LockKeyhole size={15} className="mt-0.5 shrink-0" /> La CURP y tu domicilio solo los ves tú: los reclutadores no tienen acceso.</div><div>{error && <p role="alert" className="mb-2 max-w-xs text-xs text-red-600">{error}</p>}<button type="submit" disabled={guardando} className="boton-principal w-full sm:w-auto"><Save size={17} /> {guardando ? 'Guardando…' : 'Guardar cambios'}</button></div></div>
    </form>
  </div>;
}
