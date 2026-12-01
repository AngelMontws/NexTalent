/**
 * NexTalent — BusquedaCandidato
 * Muestra vacantes y filtros, y confirma una postulación (con el CV del perfil).
 * Los nombres propios están en español; React, HTML y Tailwind mantienen su sintaxis oficial.
 */
import { useEffect, useMemo, useState } from 'react';
import { ArrowLeft, ArrowRight, Bell, BriefcaseBusiness, Check, CheckCircle2, Clock3, MailWarning, MapPin, Search, ShieldCheck, SlidersHorizontal, Sparkles } from 'lucide-react';
import { calcularCoincidencia, estaDisponible, formatearSalario, validarEnlaceEmpresa } from '../datos';
import { reenviarVerificacion } from '../api/autenticacion';
import { mensajeDeError } from '../api/cliente';

const NIVEL = { 'Básico': 1, 'Intermedio': 2, 'Avanzado': 3 } as const;
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import * as apiVacantes from '../api/vacantes';
import type { Vacante, ModalidadVacante, JornadaVacante } from '../tipos';
import { AvatarIniciales, TarjetaVacante, TituloPantalla, EmpresaVerificada } from '../componentes/ComponentesUI';
import VentanaModal from '../componentes/VentanaModal';
import SeccionCv from '../componentes/SeccionCv';
import ReportarVacante from '../componentes/ReportarVacante';

/** Establece la estructura de datos de FiltrosBusqueda. */
interface FiltrosBusqueda { modalidad: ModalidadVacante | ''; ubicacion: string; salarioMinimo: number; jornada: JornadaVacante | ''; habilidades: string[]; }
/** Valores por defecto de los filtros de búsqueda. */
const filtrosVacios: FiltrosBusqueda = { modalidad: '', ubicacion: '', salarioMinimo: 0, jornada: '', habilidades: [] };
/** Indica si una vacante cumple el texto y todos los filtros elegidos. */
/** Filtra las vacantes por búsqueda, sueldo, habilidad, modalidad y ubicación. */
/** HU-04.01: el texto lo resuelve Vacantes con búsqueda de texto completo (título y descripción, sin acentos).
 * Además se acepta coincidencia local sin acentos en empresa, ubicación y habilidades (y mientras llega la respuesta). */
interface CriterioTexto { termino: string; ids: Set<string> | null; }
const sinAcentos = (texto: string) => texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
const cumpleTexto = (vacante: Vacante, criterio: CriterioTexto) => {
  const termino = sinAcentos(criterio.termino.trim());
  if (!termino) return true;
  if (criterio.ids?.has(vacante.identificador)) return true;
  return sinAcentos(`${vacante.titulo} ${vacante.empresa} ${vacante.ubicacion} ${vacante.habilidades.map(habilidad => habilidad.nombre).join(' ')}`).includes(termino);
};
const cumpleFiltros = (vacante: Vacante, filtros: FiltrosBusqueda, termino: CriterioTexto) => {
  return cumpleTexto(vacante, termino)
    && (!filtros.ubicacion || vacante.ubicacion === filtros.ubicacion)
    && (!filtros.modalidad || vacante.modalidad === filtros.modalidad)
    && (!filtros.jornada || vacante.jornada === filtros.jornada)
    && filtros.habilidades.every(nombre => vacante.habilidades.some(habilidad => habilidad.nombre === nombre))
    && (!filtros.salarioMinimo || vacante.salarioMaximo >= filtros.salarioMinimo);
};
/** Muestra los filtros y el número de coincidencias para cada alternativa. */
const ControlesFiltros = ({ valor: valor, establecerValor: establecerValor, vacantes: vacantes, termino: termino }: { valor: FiltrosBusqueda; establecerValor: (valor: FiltrosBusqueda) => void; vacantes: Vacante[]; termino: CriterioTexto; }) => {
  /** Ejecuta la operación cantidad dentro del frontend. */
  const cantidad = (campo: Exclude<keyof FiltrosBusqueda, 'habilidades'>, choice: string | number) => vacantes.filter(elemento => cumpleFiltros(elemento, { ...valor, [campo]: choice }, termino)).length;
  const { catalogoHabilidades: catalogoHabilidades } = usarAplicacion();
  /** HU-04.02 c1: vacantes que quedarían si además se marca esta habilidad (respeta los demás filtros). */
  const cantidadHabilidad = (nombre: string) => valor.habilidades.includes(nombre)
    ? vacantes.filter(elemento => cumpleFiltros(elemento, valor, termino)).length
    : vacantes.filter(elemento => cumpleFiltros(elemento, { ...valor, habilidades: [...valor.habilidades, nombre] }, termino)).length;
  // Las ubicaciones salen de las vacantes publicadas, escritas tal como las guarda el servidor.
  const ubicaciones = [...new Set(vacantes.map(elemento => elemento.ubicacion))].sort((a, b) => a.localeCompare(b, 'es'));
  // Vista: organiza los elementos que la persona puede consultar o utilizar.
  return <div className="space-y-5">
    <div><label className="etiqueta-campo" htmlFor="filter-city">Ubicación</label><select id="filter-city" className="campo" value={valor.ubicacion} onChange={evento => establecerValor({ ...valor, ubicacion: evento.target.value })}><option value="">Todas las ubicaciones</option>{ubicaciones.map(elemento => <option key={elemento} value={elemento}>{elemento} ({cantidad('ubicacion', elemento)})</option>)}</select></div>
    <div><label className="etiqueta-campo" htmlFor="filter-mode">Modalidad</label><select id="filter-mode" className="campo" value={valor.modalidad} onChange={evento => establecerValor({ ...valor, modalidad: evento.target.value as FiltrosBusqueda['modalidad'] })}><option value="">Todas las modalidades</option>{(['Remoto', 'Híbrido', 'Presencial'] as const).map(elemento => <option key={elemento} value={elemento}>{elemento} ({cantidad('modalidad', elemento)})</option>)}</select></div>
    <div><label className="etiqueta-campo" htmlFor="filter-salary">Salario mínimo mensual</label><select id="filter-salary" className="campo" value={valor.salarioMinimo} onChange={evento => establecerValor({ ...valor, salarioMinimo: Number(evento.target.value) })}><option value={0}>Cualquier salario</option>{[10000, 15000, 20000, 25000, 30000].map(elemento => <option value={elemento} key={elemento}>Desde {formatearSalario(elemento)} ({cantidad('salarioMinimo', elemento)})</option>)}</select></div>
    <fieldset className="min-w-0"><legend className="etiqueta-campo">Habilidades</legend>
      <p className="mb-2 text-xs leading-5 text-slate-500">Selecciona varias; la vacante debe incluir todas las elegidas.</p>
      <div className="max-h-44 space-y-1 overflow-y-auto rounded-xl border border-slate-200 p-2 dark:border-slate-700" aria-label="Filtrar por varias habilidades">
        {catalogoHabilidades.map(nombre => <label key={nombre} className="flex min-h-10 cursor-pointer items-center gap-2 rounded-lg px-2 hover:bg-slate-50 dark:hover:bg-slate-800"><input type="checkbox" className="h-4 w-4 shrink-0 accent-[#CD9901]" checked={valor.habilidades.includes(nombre)} onChange={evento => establecerValor({ ...valor, habilidades: evento.target.checked ? [...valor.habilidades, nombre] : valor.habilidades.filter(habilidad => habilidad !== nombre) })} /><span className="min-w-0 flex-1 text-sm">{nombre}</span><span className="shrink-0 text-xs tabular-nums text-slate-400">{cantidadHabilidad(nombre)}</span></label>)}
      </div>
      {valor.habilidades.length > 0 && <p className="mt-2 text-xs font-medium">{valor.habilidades.length} habilidad(es) seleccionada(s)</p>}
    </fieldset>
    <div><label className="etiqueta-campo" htmlFor="filter-shift">Jornada</label><select id="filter-shift" className="campo" value={valor.jornada} onChange={evento => establecerValor({ ...valor, jornada: evento.target.value as FiltrosBusqueda['jornada'] })}><option value="">Todas las jornadas</option>{(['Tiempo completo', 'Medio tiempo', 'Por turnos'] as const).map(elemento => <option key={elemento} value={elemento}>{elemento} ({cantidad('jornada', elemento)})</option>)}</select></div>
  </div>;
};

/** Enseña el salario, requisitos y controles para postularse. */
function DetalleVacante({ vacante: vacante, alRegresar: alRegresar, alPostular: alPostular }: { vacante: Vacante; alRegresar: () => void; alPostular: () => void; }) {
  const { perfil: perfil, postulaciones: postulaciones, idCandidatoActual: idCandidatoActual } = usarAplicacion();
  const postulacionExistente = postulaciones.some(elemento => elemento.idVacante === vacante.identificador && elemento.idCandidato === idCandidatoActual);
  // Vista: organiza los elementos que la persona puede consultar o utilizar.
  return <div className="panel overflow-hidden lg:sticky lg:top-24">
    <div className="border-b border-slate-100 p-5 dark:border-slate-800 sm:p-6">
      <button onClick={alRegresar} className="mb-5 inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-[#806000] dark:text-[#D4AF36] md:hidden" type="button"><ArrowLeft size={17} /> Volver a resultados</button>
      <div className="flex items-start gap-3"><AvatarIniciales iniciales={vacante.inicialesEmpresa} tamanio="lg" /><div className="min-w-0 flex-1"><h2 className="text-xl font-extrabold leading-tight tracking-tight">{vacante.titulo}</h2><div className="mt-1 flex flex-wrap items-center gap-2 text-sm text-slate-500">{validarEnlaceEmpresa(vacante.sitioWeb) ? <a href={validarEnlaceEmpresa(vacante.sitioWeb)!} target="_blank" rel="noopener noreferrer" className="font-semibold text-[#806000] dark:text-[#D4AF36] underline-offset-2 hover:underline focus-visible:underline" title={`Visitar la página web de ${vacante.empresa}`}>{vacante.empresa}</a> : <span>{vacante.empresa}</span>}<EmpresaVerificada pequeno /></div></div></div>
      <div className="mt-5 text-2xl font-extrabold tracking-tight">{formatearSalario(vacante.salarioMinimo)} – {formatearSalario(vacante.salarioMaximo)}</div>
      <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">MXN mensuales · {vacante.tipoSalario.toLowerCase()}</p>
      <div className="mt-4 flex flex-wrap gap-2"><span className="insignia bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200"><MapPin size={13} />{vacante.ubicacion}</span><span className="insignia bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200">{vacante.modalidad}</span><span className="insignia bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200">{vacante.jornada}</span></div>
      <button type="button" disabled={postulacionExistente || perfil.emailVerificado === false} className="boton-principal mt-5 w-full" onClick={alPostular}>{postulacionExistente ? <><CheckCircle2 size={17} /> Ya te postulaste</> : perfil.emailVerificado === false ? <><MailWarning size={17} /> Verifica tu correo para postularte</> : <><BriefcaseBusiness size={17} /> Postularme ahora <ArrowRight size={16} /></>}</button>
      <p className="mt-2 text-center text-xs text-slate-400">Puedes subir tu CV en PDF al confirmar o desde «Mi cuenta»</p>
      <ReportarVacante idVacante={vacante.identificador} titulo={vacante.titulo} />
    </div>
    <div className="max-h-none space-y-6 p-5 dark:text-slate-200 sm:p-6 2xl:max-h-[calc(100vh-520px)] 2xl:min-h-[280px] 2xl:overflow-auto">
      <section><h3 className="text-sm font-bold">Sobre esta oportunidad</h3><p className="mt-2 text-sm leading-7 text-slate-600 dark:text-slate-300">{vacante.descripcion}</p></section>
      <section><h3 className="text-sm font-bold">Habilidades requeridas</h3><p className="mt-1 text-xs text-slate-500">Cumples {calcularCoincidencia(vacante, perfil.habilidades).coincidentes} de {calcularCoincidencia(vacante, perfil.habilidades).total} requeridas · <strong>{calcularCoincidencia(vacante, perfil.habilidades).porcentaje}% coincidencia</strong>. En verde, las que tienes con el nivel pedido o mayor.</p><div className="mt-3 flex flex-wrap gap-2">{vacante.habilidades.map(elemento => { const cumple = perfil.habilidades.some(propia => propia.nombre === elemento.nombre && NIVEL[propia.nivel] >= NIVEL[elemento.nivel]); return <span key={elemento.nombre} className={`insignia ${cumple ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300' : 'bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300'}`}>{cumple && <Check size={12} />} {elemento.nombre} · {elemento.nivel}{elemento.deseable ? ' · deseable' : ''}</span>; })}</div></section>
      <section><h3 className="text-sm font-bold">Lo que harás</h3><ul className="mt-2 list-inside list-disc space-y-2 text-sm leading-relaxed text-slate-600 dark:text-slate-300">{vacante.responsabilidades.map(elemento => <li key={elemento}>{elemento}</li>)}</ul></section>
      <section><h3 className="text-sm font-bold">Beneficios</h3><ul className="mt-2 space-y-2">{vacante.prestaciones.map(b => <li key={b} className="flex gap-2 text-sm text-slate-600 dark:text-slate-300"><Check size={16} className="shrink-0 text-emerald-600" />{b}</li>)}</ul></section>
      <div className="rounded-xl border border-slate-200 p-3 dark:border-slate-700"><div className="flex items-center gap-2 text-sm font-semibold"><ShieldCheck className="text-emerald-600" size={17} /> Empresa verificada</div><p className="mt-1 text-xs text-slate-500">Índice de respuesta: <strong>{vacante.indiceRespuesta}%</strong> de postulaciones respondidas.</p><p className="mt-1 flex items-center gap-1 text-xs text-slate-500"><Clock3 size={12} /> Vacante activa hasta el {new Intl.DateTimeFormat('es-MX', { day: 'numeric', month: 'long' }).format(new Date(vacante.fechaVencimiento))}</p></div>
    </div>
  </div>;
}

/** Construye el buscador y abre el formulario de postulación. */
export default function BusquedaCandidato({ alVerPostulaciones, similarA = null, alVerSimilares, alQuitarSimilares }: { alVerPostulaciones: () => void; similarA?: string | null; alVerSimilares?: (idVacante: string) => void; alQuitarSimilares?: () => void; }) {
  const { vacantes: vacantes, perfil: perfil, postulaciones: postulaciones, postular: postular, recargarPerfil: recargarPerfil, idCandidatoActual: idCandidatoActual, notificar } = usarAplicacion();
  const [reenviandoVerificacion, establecerReenviandoVerificacion] = useState(false);
  const solicitarReenvio = async () => {
    if (!perfil.correo) return;
    establecerReenviandoVerificacion(true);
    try {
      await reenviarVerificacion(perfil.correo);
      notificar('Te enviamos un nuevo enlace de verificación a tu correo.');
    } catch (error) {
      notificar(mensajeDeError(error));
    } finally {
      establecerReenviandoVerificacion(false);
    }
  };
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [termino, establecerTermino] = useState('');
  // HU-04.01: 300 ms después de dejar de escribir se consulta la búsqueda de texto completo del servidor.
  const [idsTexto, establecerIdsTexto] = useState<Set<string> | null>(null);
  useEffect(() => {
    if (!termino.trim()) { establecerIdsTexto(null); return; }
    let vigente = true;
    const espera = setTimeout(() => {
      apiVacantes.buscarIdsPorTexto(termino).then(ids => { if (vigente) establecerIdsTexto(ids); }).catch(() => { if (vigente) establecerIdsTexto(null); });
    }, 300);
    return () => { vigente = false; clearTimeout(espera); };
  }, [termino]);
  const criterioTexto = useMemo<CriterioTexto>(() => ({ termino, ids: idsTexto }), [termino, idsTexto]);
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [filtros, establecerFiltros] = useState<FiltrosBusqueda>(filtrosVacios);
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [filtrosAbiertos, establecerFiltrosAbiertos] = useState(false);
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [idSeleccionado, establecerIdSeleccionado] = useState<string>('');
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [detalleMovil, establecerDetalleMovil] = useState(false);
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [postulando, establecerPostulando] = useState(false);
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [folio, establecerFolio] = useState<string | null>(null);
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const activas = useMemo(() => vacantes.filter(estaDisponible), [vacantes]);
  // HU-05.01 c3 y HU-05.03 c4: «similares» = las abiertas que más coinciden con tu perfil, sin la vacante de origen.
  const filtradas = useMemo(() => {
    const base = activas.filter(elemento => cumpleFiltros(elemento, filtros, criterioTexto));
    if (!similarA) return base;
    return base.filter(v => v.identificador !== similarA)
      .map(v => ({ v, pct: calcularCoincidencia(v, perfil.habilidades).porcentaje }))
      .sort((a, b) => b.pct - a.pct)
      .map(x => x.v);
  }, [activas, criterioTexto, filtros, similarA, perfil.habilidades]);
  const tituloOrigen = similarA ? (postulaciones.find(p => p.idVacante === similarA)?.tituloVacante ?? vacantes.find(v => v.identificador === similarA)?.titulo) : undefined;
  const elegida = filtradas.find(elemento => elemento.identificador === idSeleccionado) || filtradas[0];
  const totalPostuladas = postulaciones.filter(elemento => elemento.idCandidato === idCandidatoActual).length;
  /** Comprueba el CV obligatorio antes de registrar la solicitud. */
  // El CV no viaja con la postulación: el reclutador abre el que el candidato tenga en su perfil (HU-02.02).
  const realizarPostulacion = async () => { if (!elegida) return; const id = elegida.identificador; const resultado = await postular(id, () => { establecerPostulando(false); alVerSimilares?.(id); }); if (resultado) { establecerFolio(resultado); establecerPostulando(false); } };
  // Vista: organiza los elementos que la persona puede consultar o utilizar.
  return <div className="space-y-6">
    <div className="flex flex-wrap items-end justify-between gap-4"><TituloPantalla sobretitulo="Explora oportunidades" titulo={`Hola, ${perfil.nombre.split(' ')[0]} 👋`} subtitulo="Encuentra empleos con salario visible, empresas verificadas y seguimiento real de tu postulación." /><div className="hidden items-center gap-2 rounded-xl bg-[#FEF9DF] px-4 py-3 text-sm text-[#745500] dark:bg-[#514324]/40 dark:text-[#F6F0B3] sm:flex"><Sparkles size={17} /><span><strong>{totalPostuladas}</strong> postulaciones en tu perfil</span></div></div>
    {perfil.emailVerificado === false && <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-900 dark:border-amber-700 dark:bg-amber-950/40 dark:text-amber-200"><div className="flex items-start gap-2.5"><MailWarning size={19} className="mt-0.5 shrink-0" /><span><strong>Tu correo aún no está verificado.</strong> Revisa tu bandeja de entrada y abre el enlace de confirmación para poder postularte a vacantes.</span></div><button type="button" className="boton-secundario !min-h-9 !text-xs" disabled={reenviandoVerificacion} onClick={() => void solicitarReenvio()}>{reenviandoVerificacion ? 'Enviando…' : 'Reenviar correo'}</button></div>}
    {similarA && <div role="status" className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-[#E6D9AE] bg-[#FEF9DF] p-4 text-sm text-[#4B380D] dark:border-[#594623] dark:bg-[#514324]/40 dark:text-[#F6F0B3]"><span>{activas.some(v => v.identificador === similarA) ? <><strong>Vacantes similares a {tituloOrigen ? `«${tituloOrigen}»` : 'la que viste'}.</strong> Ordenadas por lo que más coincide con tu perfil.</> : <><strong>{tituloOrigen ? `«${tituloOrigen}»` : 'Esa vacante'} ya no recibe postulaciones.</strong> Estas siguen abiertas, ordenadas por lo que más coincide con tu perfil.</>}</span><button type="button" className="boton-secundario !min-h-9 !text-xs" onClick={alQuitarSimilares}>Ver todas las vacantes</button></div>}
    <div className="relative"><Search size={19} className="pointer-events-none absolute left-4 top-1/2 -translate-y-1/2 text-slate-400" /><input aria-label="Buscar por puesto, empresa o habilidad" className="campo h-13 !rounded-2xl !pl-12 !pr-4 !text-sm shadow-suave" value={termino} onChange={evento => establecerTermino(evento.target.value)} placeholder="Puesto, empresa o habilidad…" /></div>
    <div className="md:grid md:grid-cols-[minmax(0,.94fr)_minmax(0,1.06fr)] md:items-start md:gap-4 2xl:grid-cols-[210px_minmax(0,.97fr)_minmax(0,1.03fr)] 2xl:gap-5">
      <aside className="panel hidden p-5 2xl:sticky 2xl:top-24 2xl:block"><div className="mb-5 flex items-center justify-between"><h2 className="font-bold">Filtrar vacantes</h2><SlidersHorizontal size={16} className="text-slate-400" /></div><ControlesFiltros valor={filtros} establecerValor={establecerFiltros} vacantes={activas} termino={criterioTexto} /><button type="button" onClick={() => establecerFiltros(filtrosVacios)} className="boton-discreto mt-5 w-full">Limpiar filtros</button></aside>
      <div className={`${detalleMovil ? 'hidden md:block' : 'block'} min-w-0 space-y-3`}>
        <div className="flex items-center justify-between gap-2 pb-1"><p className="text-sm font-semibold">{filtradas.length} vacante{filtradas.length !== 1 && 's'} encontrada{filtradas.length !== 1 && 's'}</p><button type="button" className="boton-secundario !min-h-10 !px-3 2xl:hidden" onClick={() => establecerFiltrosAbiertos(true)}><SlidersHorizontal size={16} /> Filtros {(filtros.habilidades.length + [filtros.ubicacion, filtros.modalidad, filtros.salarioMinimo, filtros.jornada].filter(Boolean).length) > 0 && `(${filtros.habilidades.length + [filtros.ubicacion, filtros.modalidad, filtros.salarioMinimo, filtros.jornada].filter(Boolean).length})`}</button></div>
        {filtradas.length ? filtradas.map(elemento => <TarjetaVacante key={elemento.identificador} vacante={elemento} perfil={perfil} seleccionadas={elegida?.identificador === elemento.identificador} alHacerClic={() => { establecerIdSeleccionado(elemento.identificador); establecerDetalleMovil(true); }} />) : <div className="panel p-8 text-center"><Search className="mx-auto text-slate-300" size={29} /><h3 className="mt-3 font-bold">No encontramos vacantes</h3><p className="mt-1 text-sm text-slate-500">Prueba con otros filtros o una búsqueda más amplia.</p><button type="button" onClick={() => { establecerFiltros(filtrosVacios); establecerTermino('') ;}} className="boton-secundario mt-4">Restablecer búsqueda</button></div>}
      </div>
      <div className={`${detalleMovil ? 'block' : 'hidden'} md:block md:mt-0 min-w-0`}>{elegida ? <DetalleVacante vacante={elegida} alRegresar={() => establecerDetalleMovil(false)} alPostular={() => establecerPostulando(true)} /> : <div className="panel flex min-h-[300px] items-center justify-center p-6 text-sm text-slate-400">Selecciona una vacante para ver sus detalles.</div>}</div>
    </div>
    {filtrosAbiertos && <VentanaModal titulo="Filtros de búsqueda" narrow onClose={() => establecerFiltrosAbiertos(false)}><ControlesFiltros valor={filtros} establecerValor={establecerFiltros} vacantes={activas} termino={criterioTexto} /><div className="mt-6 flex gap-2"><button type="button" className="boton-secundario flex-1" onClick={() => establecerFiltros(filtrosVacios)}>Limpiar</button><button type="button" className="boton-principal flex-1" onClick={() => establecerFiltrosAbiertos(false)}>Ver {filtradas.length} resultados</button></div></VentanaModal>}
    {postulando && elegida && <VentanaModal titulo="Confirmar postulación" narrow onClose={() => establecerPostulando(false)}><div className="space-y-5"><div className="rounded-xl bg-slate-50 p-4 dark:bg-slate-800"><p className="text-sm font-bold">{elegida.titulo}</p><p className="mt-1 text-sm text-slate-500">{elegida.empresa} · {formatearSalario(elegida.salarioMinimo)} – {formatearSalario(elegida.salarioMaximo)}</p></div><div><p className="text-xs font-semibold uppercase tracking-wider text-slate-500">Tu perfil se enviará con estos datos</p><p className="mt-3 font-semibold">{perfil.nombre}</p><p className="mt-1 text-sm text-slate-500">{perfil.correo} · {perfil.ubicacion}</p><div className="mt-3 flex flex-wrap gap-1.5">{perfil.habilidades.map(elemento => <span key={elemento.nombre} className="insignia bg-[#FEF9DF] text-[#745500] dark:bg-[#514324] dark:text-[#F6F0B3]">{elemento.nombre}</span>)}</div></div><div><p className="mb-2 text-sm font-bold">Tu CV</p><SeccionCv compacta tieneCv={!!perfil.tieneCv} alCambiar={() => void recargarPerfil()} /><p className="mt-2 text-xs text-slate-500">{perfil.tieneCv ? 'El reclutador verá el CV de tu perfil.' : 'Es opcional, pero ayuda a que te elijan: el reclutador lo verá junto con tu perfil.'}</p></div><p className="rounded-xl bg-slate-50 p-3 text-xs leading-5 text-slate-600 dark:bg-slate-800 dark:text-slate-300">Te avisaremos por correo cada cambio de estado; si vinculas tu WhatsApp en «Mi cuenta», también por ahí.</p><button type="button" className="boton-principal w-full" onClick={realizarPostulacion}><CheckCircle2 size={17} /> Confirmar y postularme</button></div></VentanaModal>}
    {folio && <VentanaModal titulo="¡Postulación enviada!" narrow onClose={() => establecerFolio(null)}><div className="space-y-4 text-center"><div className="mx-auto flex h-16 w-16 items-center justify-center rounded-full bg-emerald-50 text-emerald-600"><CheckCircle2 size={31} /></div><p className="text-sm text-slate-600 dark:text-slate-300">Tu perfil se envió correctamente. Guarda este folio para consultar el avance.</p><div className="rounded-xl border border-dashed border-[#D4AF36] bg-[#FEF9DF] p-4 text-lg font-extrabold tracking-[.12em] text-[#745500] dark:border-[#D4AF36] dark:bg-[#514324] dark:text-[#F6F0B3]">{folio}</div><div className="flex gap-2"><button type="button" className="boton-secundario flex-1" onClick={() => establecerFolio(null)}>Seguir buscando</button><button type="button" className="boton-principal flex-1" onClick={() => { establecerFolio(null); alVerPostulaciones() ;}}>Mis postulaciones <ArrowRight size={15} /></button></div><p className="flex items-center justify-center gap-1 text-xs text-slate-400"><Bell size={13} /> Los cambios de estado aparecerán en tu tablero.</p></div></VentanaModal>}
  </div>;
}
