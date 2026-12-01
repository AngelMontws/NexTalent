/**
 * NexTalent — TableroReclutador
 * Visualiza los candidatos por etapas y permite cambiar sus estados.
 * Los nombres propios están en español; React, HTML y Tailwind mantienen su sintaxis oficial.
 */
import { useMemo, useState, type DragEvent } from 'react';
import { Eye, FileText, ArrowRight, CalendarClock, CheckCheck, Clock3, GripVertical, LayoutDashboard, Mail, MapPin, Search, Users, X } from 'lucide-react';
import { TODOS_LOS_ESTADOS, destinosPermitidos, puedeMoverEtapa, diasEnEtapa, formatearFecha, estaDisponible, formatearSalario } from '../datos';
import { usarAplicacion } from '../contexto/ContextoAplicacion';
import { abrirCv } from '../api/perfil';
import { mensajeDeError } from '../api/cliente';
import { AvatarIniciales, TituloPantalla, InsigniaEstado } from '../componentes/ComponentesUI';
import VentanaModal from '../componentes/VentanaModal';
import type { Postulacion, EstadoPostulacion, Vacante } from '../tipos';

const estilosPorEstado: Record<EstadoPostulacion, string> = {
  'Enviada': 'border-t-slate-400', 'Vista': 'border-t-sky-500', 'En revisión': 'border-t-[#CD9901]', 'Entrevista': 'border-t-violet-500', 'Oferta / Contratado': 'border-t-green-600', 'No seleccionado': 'border-t-rose-500'
};
/** HU-06.03: texto sugerido al descartar; el reclutador lo puede editar. Llega al candidato por correo. */
const MENSAJE_DESCARTE = 'Gracias por tu interés en la vacante. En esta ocasión continuaremos con otros perfiles; te invitamos a seguir postulándote en NexTalent.';
/** Calcula los días hábiles transcurridos entre dos fechas. */
function diasHabiles(start: string, end: Date = new Date()) { const dia = new Date(start); dia.setHours(0, 0, 0, 0); let total = 0; for (let indice = 0; dia < end && indice < 180; indice++, dia.setDate(dia.getDate() + 1)) { if (dia.getDay() !== 0 && dia.getDay() !== 6) total++; } return total; }
/** Ejecuta la operación iniciales dentro del frontend. */
const iniciales = (nombre: string) => nombre.split(' ').slice(0, 2).map(elemento => elemento[0]).join('').toUpperCase();
/** Usa el porcentaje que guardó el servidor al postularse (RN-03); si no viene, lo estima. */
const coincidenciaCandidato = (postulacion: Postulacion, vacante: Vacante) => postulacion.coincidencia ?? Math.round(vacante.habilidades.filter(elemento => postulacion.habilidadesCandidato.includes(elemento.nombre)).length / Math.max(1, vacante.habilidades.length) * 100);

/** Gestiona los candidatos en etapas del tablero Kanban. */
export default function TableroReclutador({ alPublicar: alPublicar }: { alPublicar: () => void; }) {
  const { vacantes, vacantesReclutador, postulaciones, moverPostulaciones, abrirPerfilCandidato, idEmpresaActual, cargandoPostulaciones, notificar } = usarAplicacion();
  // Solo las vacantes de la empresa del token (incluye cerradas para poder revisar su historial); el servidor también lo valida (403).
  const propias = useMemo(
    () => vacantesReclutador.length > 0 ? vacantesReclutador : vacantes.filter(elemento => elemento.idEmpresa === idEmpresaActual),
    [vacantes, vacantesReclutador, idEmpresaActual]
  );
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [idVacanteSeleccionada, establecerIdVacanteSeleccionada] = useState('');
  const vacanteActual = propias.find(elemento => elemento.identificador === idVacanteSeleccionada) || propias[0];
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [busqueda, establecerBusqueda] = useState('');
  // HU-06.01: filtros por habilidad requerida que cumple y por coincidencia mínima. El orden (por coincidencia) lo da el servidor.
  const [habilidadFiltro, establecerHabilidadFiltro] = useState('');
  const [coincidenciaMinima, establecerCoincidenciaMinima] = useState(0);
  // HU-06.01 c4: 'rango' = espera hasta el máximo de la vacante; un número = espera hasta ese monto.
  const [salarioFiltro, establecerSalarioFiltro] = useState<'' | 'rango' | number>('');
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [etapaMovil, establecerEtapaMovil] = useState<EstadoPostulacion>('Enviada');
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [seleccionadas, establecerSeleccionadas] = useState<string[]>([]);
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [estadoDestino, establecerEstadoDestino] = useState<EstadoPostulacion>('En revisión');
  // Estado local: conserva este dato y actualiza la pantalla cuando cambia.
  const [candidatoAbierto, establecerCandidatoAbierto] = useState<string | null>(null);
  // HU-06.03: confirmación de la acción masiva y mensaje editable para los candidatos.
  const [confirmacionAbierta, establecerConfirmacionAbierta] = useState(false);
  const [mensajeCandidatos, establecerMensajeCandidatos] = useState(MENSAJE_DESCARTE);
  // HU-06.02: descartar o reactivar pide el motivo en una ventana (también al arrastrar la tarjeta).
  const [pendiente, establecerPendiente] = useState<{ ids: string[]; estado: EstadoPostulacion; reactiva: boolean; mensaje?: string } | null>(null);
  const [motivo, establecerMotivo] = useState('');
  const [mensajeIndividual, establecerMensajeIndividual] = useState(MENSAJE_DESCARTE);
  const todas = useMemo(() => postulaciones.filter(elemento => elemento.idVacante === vacanteActual?.identificador), [postulaciones, vacanteActual?.identificador]);
  /** Sin salario capturado no se descarta: el reclutador lo ve y decide. */
  const cumpleSalario = (p: Postulacion) => {
    if (salarioFiltro === '' || p.salarioEsperado == null) return true;
    const tope = salarioFiltro === 'rango' ? vacanteActual?.salarioMaximo ?? Infinity : salarioFiltro;
    return p.salarioEsperado <= tope;
  };
  const filtradas = useMemo(() => todas.filter(elemento => `${elemento.nombreCandidato} ${elemento.folio} ${elemento.habilidadesCandidato.join(' ')}`.toLowerCase().includes(busqueda.toLowerCase())
    && (!habilidadFiltro || elemento.habilidadesCandidato.includes(habilidadFiltro))
    && (elemento.coincidencia ?? 0) >= coincidenciaMinima
    && cumpleSalario(elemento)), [todas, busqueda, habilidadFiltro, coincidenciaMinima, salarioFiltro, vacanteActual?.salarioMaximo]); // eslint-disable-line react-hooks/exhaustive-deps
  const open = postulaciones.find(elemento => elemento.identificador === candidatoAbierto);
  const totalPendientes = todas.filter(elemento => elemento.estado !== 'Oferta / Contratado' && elemento.estado !== 'No seleccionado');
  const atrasadas = totalPendientes.filter(elemento => diasHabiles(elemento.fechaActualizacion) >= 10).length;
  const cantidadPendientes = todas.filter(elemento => elemento.estado === 'Enviada' || elemento.estado === 'Vista' || elemento.estado === 'En revisión').length;
  /** Ejecuta la operación alternarSeleccion dentro del frontend. */
  const alternarSeleccion = (identificador: string) => establecerSeleccionadas(anterior => anterior.includes(identificador) ? anterior.filter(valor => valor !== identificador) : [...anterior, identificador]);
  /** Ejecuta la operación cambiarEstado dentro del frontend. */
  const cambiarEstado = async (identificadores: string[], estado: EstadoPostulacion, mensajeCandidato?: string, motivoDado?: string) => {
    const reactiva = estado !== 'No seleccionado' && postulaciones.some(p => identificadores.includes(p.identificador) && p.estado === 'No seleccionado');
    // Descartar uno a uno (lista o arrastre) o reactivar: primero se pide el motivo. La acción masiva ya trae su mensaje.
    const pideMotivo = reactiva || (estado === 'No seleccionado' && mensajeCandidato === undefined);
    if (pideMotivo && motivoDado === undefined) {
      establecerMotivo(''); establecerMensajeIndividual(MENSAJE_DESCARTE);
      establecerPendiente({ ids: identificadores, estado, reactiva, mensaje: mensajeCandidato });
      return;
    }
    establecerSeleccionadas([]);
    await moverPostulaciones(identificadores, estado, motivoDado, mensajeCandidato);
  };
  /** Confirma la ventana del motivo y hace el movimiento. */
  const confirmarPendiente = () => {
    if (!pendiente || !motivo.trim()) return;
    const mensaje = pendiente.reactiva ? pendiente.mensaje : mensajeIndividual.trim() || undefined;
    establecerPendiente(null);
    void cambiarEstado(pendiente.ids, pendiente.estado, mensaje, motivo.trim());
  };
  const nombresPendientes = pendiente ? postulaciones.filter(p => pendiente.ids.includes(p.identificador)).map(p => p.nombreCandidato) : [];
  /** Abre el detalle; si estaba "Enviada", el servidor la pasa a "Vista" y en móvil seguimos la tarjeta a "Vista". */
  const abrirCandidato = (identificador: string) => {
    const eraEnviada = todas.find(p => p.identificador === identificador)?.estado === 'Enviada';
    establecerCandidatoAbierto(identificador);
    if (eraEnviada && etapaMovil === 'Enviada') establecerEtapaMovil('Vista');
    void abrirPerfilCandidato(identificador);
  };
  /** Ejecuta la operación soltarTarjeta dentro del frontend. */
  const soltarTarjeta = (evento: DragEvent, estado: EstadoPostulacion) => {
    evento.preventDefault();
    const identificador = evento.dataTransfer.getData('text/plain');
    const origen = todas.find(elemento => elemento.identificador === identificador);
    if (!origen || origen.estado === estado) return;
    if (!puedeMoverEtapa(origen.estado, estado)) {
      notificar(`No se puede mover una postulación de «${origen.estado}» directamente a «${estado}».`);
      return;
    }
    void cambiarEstado([identificador], estado);
  };
  /** Ejecuta la operación tarjetaCandidato dentro del frontend. */
  const tarjetaCandidato = (elemento: Postulacion) => <article draggable onDragStart={evento => evento.dataTransfer.setData('text/plain', elemento.identificador)} key={elemento.identificador} className="cursor-grab rounded-xl border border-slate-200 bg-white p-3 shadow-sm active:cursor-grabbing dark:border-slate-700 dark:bg-slate-900">
    <div className="flex items-start gap-2.5"><label className="mt-1 shrink-0" aria-label={`Seleccionar a ${elemento.nombreCandidato}`}><input aria-label={`Seleccionar a ${elemento.nombreCandidato}`} type="checkbox" className="h-4 w-4 accent-[#CD9901]" checked={seleccionadas.includes(elemento.identificador)} onChange={() => alternarSeleccion(elemento.identificador)} /></label><div className="min-w-0 flex-1"><button type="button" onClick={() => abrirCandidato(elemento.identificador)} className="text-left text-sm font-bold leading-tight hover:text-[#806000] dark:text-[#D4AF36]">{elemento.nombreCandidato}</button><p className="mt-1 truncate text-xs text-slate-400">{elemento.folio}</p></div><GripVertical size={16} className="hidden shrink-0 text-slate-300 lg:block" /></div>
    <div className="mt-3 flex items-center justify-between gap-1"><span className="insignia bg-[#FEF9DF] text-[#745500] dark:bg-[#514324] dark:text-[#F6F0B3]">{vacanteActual ? coincidenciaCandidato(elemento, vacanteActual) : 0}% match</span><span className={`inline-flex items-center gap-1 text-[11px] ${diasHabiles(elemento.fechaActualizacion) >= 10 && elemento.estado !== 'No seleccionado' && elemento.estado !== 'Oferta / Contratado' ? 'font-semibold text-amber-700 dark:text-amber-300' : 'text-slate-400'}`}><Clock3 size={12} />{diasEnEtapa(elemento.fechaActualizacion)} d</span></div>
    <div className="mt-3 border-t border-slate-100 pt-2.5 dark:border-slate-800"><label className="sr-only" htmlFor={`status-${elemento.identificador}`}>Cambiar etapa de {elemento.nombreCandidato}</label><select id={`status-${elemento.identificador}`} className="w-full cursor-pointer rounded-lg border border-slate-200 bg-white px-2 py-2 text-xs font-semibold text-slate-600 focus:border-[#CD9901] focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200" value={elemento.estado} onChange={evento => { establecerEtapaMovil(evento.target.value as EstadoPostulacion); void cambiarEstado([elemento.identificador], evento.target.value as EstadoPostulacion); }}>{destinosPermitidos(elemento.estado).map(etapa => <option key={etapa} value={etapa}>{etapa}</option>)}</select></div>
  </article>;
  // Vista: organiza los elementos que la persona puede consultar o utilizar.
  return <div className="space-y-6"><div className="flex flex-wrap items-end justify-between gap-4"><TituloPantalla sobretitulo="" titulo="Postulaciones" subtitulo="Administra tu proceso de selección por etapas y evita dejar postulaciones sin respuesta." /><button type="button" className="boton-principal" onClick={alPublicar}>Publicar vacante <ArrowRight size={16} /></button></div>
    <div className="grid grid-cols-2 gap-3 md:grid-cols-4"><div className="panel p-4"><div className="flex items-center justify-between"><span className="text-xs text-slate-500">Candidatos</span><Users size={17} className="text-[#806000] dark:text-[#D4AF36]" /></div><p className="mt-2 text-2xl font-extrabold">{todas.length}</p></div><div className="panel p-4"><div className="flex items-center justify-between"><span className="text-xs text-slate-500">Por revisar</span><LayoutDashboard size={17} className="text-[#806000] dark:text-[#D4AF36]" /></div><p className="mt-2 text-2xl font-extrabold">{cantidadPendientes}</p></div><div className="panel p-4"><div className="flex items-center justify-between"><span className="text-xs text-slate-500">En entrevista</span><CheckCheck size={17} className="text-violet-600" /></div><p className="mt-2 text-2xl font-extrabold">{todas.filter(elemento => elemento.estado === 'Entrevista').length}</p></div><div className="panel p-4"><div className="flex items-center justify-between"><span className="text-xs text-slate-500">Sin movimiento*</span><CalendarClock size={17} className="text-amber-600" /></div><p className={`mt-2 text-2xl font-extrabold ${atrasadas ? 'text-amber-600' : ''}`}>{atrasadas}</p></div></div>
    {atrasadas > 0 && <div className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800 dark:border-amber-900 dark:bg-amber-950 dark:text-amber-200"><strong>Atención:</strong> {atrasadas} postulación{atrasadas > 1 ? 'es' : ''} lleva{atrasadas === 1 ? '' : 'n'} 10 días hábiles o más sin cambios.</div>}
    <div className="panel p-4 sm:p-5"><div className="grid gap-3 md:grid-cols-[minmax(240px,1fr)_minmax(220px,1fr)]"><div><label htmlFor="kanban-vacante" className="etiqueta-campo">Vacante</label><select id="kanban-vacante" className="campo" value={vacanteActual?.identificador || ''} onChange={evento => { establecerIdVacanteSeleccionada(evento.target.value); establecerSeleccionadas([]); establecerHabilidadFiltro('') ;}}>{propias.map(elemento => <option value={elemento.identificador} key={elemento.identificador}>{elemento.titulo}{!estaDisponible(elemento) ? ' · Cerrada' : ''}</option>)}</select></div><div><label htmlFor="kanban-search" className="etiqueta-campo">Buscar candidato o folio</label><div className="relative"><Search size={16} className="absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" /><input id="kanban-search" value={busqueda} onChange={evento => establecerBusqueda(evento.target.value)} className="campo !pl-10" placeholder="Nombre, habilidad, folio…" /></div></div></div><div className="mt-3 grid gap-3 sm:grid-cols-2 md:grid-cols-[minmax(200px,1fr)_minmax(200px,1fr)_auto] md:items-end"><div><label htmlFor="kanban-habilidad" className="etiqueta-campo">Cumple la habilidad</label><select id="kanban-habilidad" className="campo" value={habilidadFiltro} onChange={evento => establecerHabilidadFiltro(evento.target.value)}><option value="">Todas</option>{(vacanteActual?.habilidades ?? []).map(h => <option key={h.nombre} value={h.nombre}>{h.nombre} ({h.nivel})</option>)}</select></div><div><label htmlFor="kanban-coincidencia" className="etiqueta-campo">Coincidencia mínima</label><select id="kanban-coincidencia" className="campo" value={coincidenciaMinima} onChange={evento => establecerCoincidenciaMinima(Number(evento.target.value))}>{[0, 25, 50, 75, 100].map(v => <option key={v} value={v}>{v === 0 ? "Cualquiera" : `${v}% o más`}</option>)}</select></div><div><label htmlFor="kanban-salario" className="etiqueta-campo">Salario esperado</label><select id="kanban-salario" className="campo" value={String(salarioFiltro)} onChange={evento => establecerSalarioFiltro(evento.target.value === '' || evento.target.value === 'rango' ? evento.target.value as '' | 'rango' : Number(evento.target.value))}><option value="">Cualquiera</option>{vacanteActual && <option value="rango">Dentro del rango ({formatearSalario(vacanteActual.salarioMaximo)} o menos)</option>}{[15000, 20000, 25000, 30000].map(v => <option key={v} value={v}>Hasta {formatearSalario(v)}</option>)}</select></div>{(habilidadFiltro || coincidenciaMinima > 0 || salarioFiltro !== '' || busqueda) && <button type="button" className="boton-discreto !text-xs" onClick={() => { establecerHabilidadFiltro(""); establecerCoincidenciaMinima(0); establecerSalarioFiltro(''); establecerBusqueda(""); }}>Limpiar filtros</button>}</div>{vacanteActual && <div className="mt-3 flex flex-wrap gap-x-4 gap-y-1 text-xs text-slate-500"><span>{vacanteActual.ubicacion} · {vacanteActual.modalidad}</span><span>{formatearSalario(vacanteActual.salarioMinimo)} – {formatearSalario(vacanteActual.salarioMaximo)}</span><span>Expira {formatearFecha(vacanteActual.fechaVencimiento)}</span></div>}</div>
    {seleccionadas.length > 0 && <div className="sticky top-3 z-20 flex flex-wrap items-center gap-2 rounded-2xl bg-slate-900 p-3 text-white shadow-xl dark:bg-slate-800"><span className="mr-2 text-sm font-semibold">{seleccionadas.length} seleccionado(s)</span><select aria-label="Etapa de destino" value={estadoDestino} onChange={evento => establecerEstadoDestino(evento.target.value as EstadoPostulacion)} className="min-h-10 flex-1 rounded-lg border border-slate-600 bg-slate-800 px-2 text-xs sm:flex-none">{TODOS_LOS_ESTADOS.filter(e => e !== 'Enviada').map(elemento => <option key={elemento} value={elemento}>{elemento}</option>)}</select><button type="button" onClick={() => { establecerMensajeCandidatos(MENSAJE_DESCARTE); establecerConfirmacionAbierta(true); }} className="min-h-10 rounded-lg bg-[#CD9901] px-3 text-xs font-bold text-[#302817] hover:bg-[#D4AF36]">Mover seleccionados</button><button type="button" aria-label="Limpiar selección" onClick={() => establecerSeleccionadas([])} className="min-h-10 p-2"><X size={18} /></button></div>}
    <div className="flex gap-2 overflow-x-auto pb-2 lg:hidden" role="tablist" aria-label="Etapas de reclutamiento">{TODOS_LOS_ESTADOS.map(etapa => <button key={etapa} type="button" role="tab" aria-selected={etapaMovil === etapa} onClick={() => establecerEtapaMovil(etapa)} className={`min-h-11 shrink-0 rounded-xl px-3 text-xs font-semibold ${etapaMovil === etapa ? 'bg-[#CD9901] text-[#302817]' : 'border border-slate-200 bg-white text-slate-600 dark:border-slate-800 dark:bg-slate-900 dark:text-slate-200'}`}>{etapa} ({filtradas.filter(elemento => elemento.estado === etapa).length})</button>)}</div>
    <div className="lg:overflow-x-auto lg:pb-4"><div className="hidden min-w-[1250px] grid-cols-6 gap-3 lg:grid">{TODOS_LOS_ESTADOS.map(stage => <section key={stage} onDragOver={evento => evento.preventDefault()} onDrop={evento => soltarTarjeta(evento, stage)} className={`min-h-[360px] rounded-xl border border-t-4 border-slate-200 bg-slate-100/70 p-2 dark:border-slate-800 dark:bg-slate-900/80 ${estilosPorEstado[stage]}`}><div className="mb-3 flex items-center justify-between gap-1 px-1"><h2 className="text-xs font-bold">{stage}</h2><span className="rounded-full bg-white px-2 py-0.5 text-xs text-slate-500 dark:bg-slate-800">{filtradas.filter(elemento => elemento.estado === stage).length}</span></div><div className="space-y-2">{filtradas.filter(elemento => elemento.estado === stage).map(tarjetaCandidato)}</div></section>)}</div>
      <div className="rounded-xl border border-t-4 border-[#CD9901] border-slate-200 bg-slate-100/70 p-3 dark:border-slate-800 dark:bg-slate-900/70 lg:hidden"><div className="mb-3 flex items-center justify-between"><h2 className="font-bold">{etapaMovil}</h2><span className="insignia bg-white text-slate-500 dark:bg-slate-800">{filtradas.filter(elemento => elemento.estado === etapaMovil).length} candidatos</span></div><div className="grid gap-3 sm:grid-cols-2 md:grid-cols-3">{filtradas.filter(elemento => elemento.estado === etapaMovil).map(tarjetaCandidato)}</div>{filtradas.filter(elemento => elemento.estado === etapaMovil).length === 0 && <p className="py-10 text-center text-sm text-slate-400">No hay candidatos en esta etapa.</p>}</div>
    </div>
    <p className="text-xs text-slate-400">* Recordatorio a los 10 días hábiles sin movimiento. En escritorio puedes arrastrar tarjetas o utilizar el selector de etapa. Los cambios se guardan en el servidor y el candidato los ve al instante.{cargandoPostulaciones ? ' Actualizando…' : ''}</p>
    {open && vacanteActual && <VentanaModal titulo="Perfil del candidato" narrow onClose={() => establecerCandidatoAbierto(null)}><div className="space-y-5"><div className="flex items-start gap-3"><AvatarIniciales iniciales={iniciales(open.nombreCandidato)} tamanio="lg" /><div className="flex-1"><h3 className="text-lg font-bold">{open.nombreCandidato}</h3><p className="mt-1 inline-flex items-center gap-1 text-xs text-slate-500"><MapPin size={12} />{open.ubicacionCandidato}</p><p className="mt-1 text-xs text-slate-500">Folio {open.folio}</p></div><InsigniaEstado estado={open.estado} /></div><div className="grid grid-cols-2 gap-3"><div className="rounded-xl bg-[#FEF9DF] p-4 dark:bg-[#514324]/40"><p className="text-2xl font-extrabold text-[#745500] dark:text-[#F6F0B3]">{coincidenciaCandidato(open, vacanteActual)}%</p><p className="text-xs text-[#806000] dark:text-[#F6F0B3]">Coincidencia</p></div><div className="rounded-xl bg-slate-50 p-4 dark:bg-slate-800"><p className="text-2xl font-extrabold">{diasEnEtapa(open.fechaActualizacion)}</p><p className="text-xs text-slate-500">Días en etapa</p></div></div><section><h4 className="text-sm font-bold">Habilidades declaradas</h4><div className="mt-2 flex flex-wrap gap-2">{((open.habilidadesDeclaradas && open.habilidadesDeclaradas.length > 0) ? open.habilidadesDeclaradas : open.habilidadesCandidato).map(elemento => <span className="insignia bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200" key={elemento}>{elemento}</span>)}</div></section><p className="text-sm"><span className="font-semibold">Salario esperado:</span> {open.salarioEsperado != null ? `${formatearSalario(open.salarioEsperado)} al mes` : <span className="text-slate-500">no lo ha indicado</span>}</p><div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-dashed border-[#DDCEA3] p-3 text-sm dark:border-[#594623]"><span className="flex items-center gap-2"><FileText size={17} className="text-[#806000] dark:text-[#D4AF36]" />{open.tieneCv ? 'CV en PDF disponible' : 'El candidato aún no sube su CV'}</span>{open.tieneCv && <button type="button" className="boton-secundario !min-h-9 !text-xs" onClick={() => abrirCv(open.idCandidato).catch(error => notificar(mensajeDeError(error)))}><Eye size={14} /> Ver CV</button>}</div><section><h4 className="mb-2 text-sm font-bold">Historial de estado</h4><div className="space-y-2">{[...open.historial].reverse().map((elemento, indice) => <div key={`${indice}-${elemento.fecha}`} className="flex items-center justify-between gap-3 border-b border-slate-100 py-2 text-xs dark:border-slate-800"><span>{elemento.estado}</span><span className="text-slate-500">{formatearFecha(elemento.fecha)}</span></div>)}</div></section><div><label htmlFor="candidate-status" className="etiqueta-campo">Mover a etapa</label><select id="candidate-status" value={open.estado} onChange={evento => { establecerEtapaMovil(evento.target.value as EstadoPostulacion); void cambiarEstado([open.identificador], evento.target.value as EstadoPostulacion); }} className="campo">{destinosPermitidos(open.estado).map(elemento => <option key={elemento} value={elemento}>{elemento}</option>)}</select></div>{open.habilidadesFaltantes && open.habilidadesFaltantes.length > 0 && <section><h4 className="text-sm font-bold">Requeridas que le faltan</h4><div className="mt-2 flex flex-wrap gap-2">{open.habilidadesFaltantes.map(elemento => <span className="insignia bg-rose-50 text-rose-700 dark:bg-rose-950 dark:text-rose-200" key={elemento}>{elemento}</span>)}</div></section>}<p className="flex items-center gap-2 rounded-lg bg-slate-50 p-3 text-xs text-slate-500 dark:bg-slate-800"><Mail size={16} /> Cada cambio de etapa le llega al candidato por correo (y por WhatsApp si lo vinculó).</p><button type="button" className="boton-principal w-full" onClick={() => establecerCandidatoAbierto(null)}>Cerrar detalle</button></div></VentanaModal>}
    {confirmacionAbierta && <VentanaModal titulo="Confirmar acción masiva" narrow onClose={() => establecerConfirmacionAbierta(false)}><div className="space-y-4">
      <p className="text-sm">Vas a mover <strong>{seleccionadas.length} postulación{seleccionadas.length !== 1 ? 'es' : ''}</strong> a <strong>«{estadoDestino}»</strong>. Cada una se valida por separado y queda en su historial; cada candidato recibe su propio aviso.</p>
      {estadoDestino === 'No seleccionado' && <label className="block"><span className="etiqueta-campo">Mensaje para los candidatos (llega por correo)</span><textarea className="campo min-h-28" maxLength={500} value={mensajeCandidatos} onChange={evento => establecerMensajeCandidatos(evento.target.value)} /><span className="mt-1 block text-right text-xs text-slate-400">{mensajeCandidatos.length}/500</span></label>}
      <div className="flex flex-wrap justify-end gap-2"><button type="button" className="boton-secundario" onClick={() => establecerConfirmacionAbierta(false)}>Cancelar</button><button type="button" className="boton-principal" onClick={() => { establecerConfirmacionAbierta(false); void cambiarEstado(seleccionadas, estadoDestino, estadoDestino === 'No seleccionado' ? mensajeCandidatos.trim() : undefined); }}>Mover {seleccionadas.length}</button></div>
    </div></VentanaModal>}
    {pendiente && <VentanaModal titulo={pendiente.reactiva ? 'Reactivar candidato' : 'Descartar candidato'} narrow onClose={() => establecerPendiente(null)}><div className="space-y-4">
      <p className="text-sm">Vas a mover {nombresPendientes.length === 1 ? <strong>{nombresPendientes[0]}</strong> : <strong>{nombresPendientes.length} postulaciones</strong>} a <strong>«{pendiente.estado}»</strong>.</p>
      <label className="block"><span className="etiqueta-campo">{pendiente.reactiva ? '¿Por qué se reconsidera? *' : 'Motivo del descarte *'}</span><textarea autoFocus className="campo min-h-24" maxLength={300} value={motivo} onChange={evento => establecerMotivo(evento.target.value)} placeholder={pendiente.reactiva ? 'Ejemplo: se reconsidera por su experiencia en SQL' : 'Ejemplo: no cumple el nivel de C# requerido'} /><span className="mt-1 flex justify-between text-xs text-slate-400"><span>Queda en el historial; el candidato no lo ve.</span><span>{motivo.length}/300</span></span></label>
      {!pendiente.reactiva && <label className="block"><span className="etiqueta-campo">Mensaje para el candidato (llega por correo)</span><textarea className="campo min-h-24" maxLength={500} value={mensajeIndividual} onChange={evento => establecerMensajeIndividual(evento.target.value)} /><span className="mt-1 block text-right text-xs text-slate-400">{mensajeIndividual.length}/500</span></label>}
      <div className="flex flex-wrap justify-end gap-2"><button type="button" className="boton-secundario" onClick={() => establecerPendiente(null)}>Cancelar</button><button type="button" className="boton-principal" disabled={!motivo.trim()} onClick={confirmarPendiente}>{pendiente.reactiva ? 'Reactivar' : 'Descartar'}</button></div>
    </div></VentanaModal>}
  </div>;
}
