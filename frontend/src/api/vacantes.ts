/**
 * NexTalent — vacantes
 * Endpoints de Vacantes (Backend 1) por el gateway: /api/vacantes y /api/habilidades.
 * Convierte las respuestas del servidor al tipo Vacante que usan las pantallas.
 */
import { pedir } from './cliente';
import type { JornadaVacante, ModalidadVacante, NivelHabilidad, NuevaVacante, Vacante } from '../tipos';

export interface HabilidadServidor { id: string; nombre: string; categoria: string; }
/** HU-02.01 criterio 4. estado: Pendiente, Aprobada o Rechazada. */
export interface PropuestaHabilidad { id: string; nombre: string; categoria: string; estado: 'Pendiente' | 'Aprobada' | 'Rechazada'; propuestaPor: string | null; }
interface TarjetaServidor { id: string; }
interface BusquedaServidor { pagina: number; tamanoPagina: number; total: number; items: TarjetaServidor[]; }
interface DetalleServidor {
  id: string; titulo: string; descripcion: string; actividades: string | null; beneficios: string | null;
  empresaId: string; nombreEmpresa: string; empresaVerificada: boolean; indiceRespuestaPct: number;
  salarioMin: number; salarioMax: number; tipoSalario: 'Bruto' | 'Neto'; modalidad: string; jornada: string; ubicacion: string;
  publicadaEn: string | null; expiraEn: string | null;
  habilidades: { habilidadId: string; nombre: string; nivel: string; esRequerida: boolean }[];
  sitioWeb?: string | null;
  estado?: string;
}

const MODALIDAD_A_PANTALLA: Record<string, ModalidadVacante> = { Presencial: 'Presencial', Hibrido: 'Híbrido', Remoto: 'Remoto' };
const MODALIDAD_A_SERVIDOR: Record<ModalidadVacante, string> = { Presencial: 'Presencial', 'Híbrido': 'Hibrido', Remoto: 'Remoto' };
const NIVEL_A_PANTALLA: Record<string, NivelHabilidad> = { Basico: 'Básico', Intermedio: 'Intermedio', Avanzado: 'Avanzado' };
const NIVEL_A_SERVIDOR: Record<NivelHabilidad, number> = { 'Básico': 1, Intermedio: 2, Avanzado: 3 };

/** Vacantes guarda las fechas en UTC sin zona; sin la "Z" el navegador las leería como hora local. */
const comoUtc = (fecha: string | null) => !fecha ? new Date().toISOString() : /[zZ]|[+-]\d\d:\d\d$/.test(fecha) ? fecha : `${fecha}Z`;
const enLineas = (texto: string | null) => (texto ?? '').split(/\r?\n/).map(linea => linea.trim()).filter(Boolean);
const iniciales = (nombre: string) => nombre.split(/\s+/).filter(Boolean).map(p => p[0]).join('').slice(0, 2).toUpperCase() || 'NT';

/** Nombres del catálogo por identificador; se llena con listarHabilidades. Postulaciones manda solo los GUID. */
const nombresPorId = new Map<string, string>();
export const nombreDeHabilidad = (id: string) => nombresPorId.get(id) ?? 'Habilidad';

/** HU-02.01 y HU-03.02: catálogo de habilidades aprobadas. */
export async function listarHabilidades(): Promise<HabilidadServidor[]> {
  const lista = await pedir<HabilidadServidor[]>('/api/habilidades', { sinToken: true });
  lista.forEach(h => nombresPorId.set(h.id, h.nombre));
  return lista;
}

function desdeDetalle(d: DetalleServidor): Vacante {
  return {
    identificador: d.id, titulo: d.titulo, empresa: d.nombreEmpresa, idEmpresa: d.empresaId,
    verificada: d.empresaVerificada, inicialesEmpresa: iniciales(d.nombreEmpresa),
    ubicacion: d.ubicacion, modalidad: MODALIDAD_A_PANTALLA[d.modalidad] ?? 'Presencial',
    jornada: d.jornada as JornadaVacante, salarioMinimo: d.salarioMin, salarioMaximo: d.salarioMax, tipoSalario: d.tipoSalario,
    habilidades: d.habilidades.map(h => ({ nombre: h.nombre, nivel: NIVEL_A_PANTALLA[h.nivel] ?? 'Básico', deseable: !h.esRequerida })),
    descripcion: d.descripcion, responsabilidades: enLineas(d.actividades), prestaciones: enLineas(d.beneficios),
    indiceRespuesta: Math.round(d.indiceRespuestaPct), fechaCreacion: comoUtc(d.publicadaEn), fechaVencimiento: comoUtc(d.expiraEn),
    activa: (d.estado ?? 'Publicada') === 'Publicada',
    sitioWeb: d.sitioWeb ?? undefined
  };
}

/** REC-01 y REC-19: todas las vacantes de la empresa del reclutador (activas, cerradas y caducadas). */
export async function listarMisVacantes(): Promise<Vacante[]> {
  const detalles = await pedir<DetalleServidor[]>('/api/vacantes/mias');
  return detalles.map(desdeDetalle);
}

/**
 * EP-04: vacantes publicadas. La búsqueda no trae habilidades ni textos largos, así que se pide el detalle de cada una.
 * Los filtros se aplican en pantalla; con el volumen de la demo basta una página de 50.
 */
export async function listarVacantes(): Promise<Vacante[]> {
  const busqueda = await pedir<BusquedaServidor>('/api/vacantes?tamanoPagina=50', { sinToken: true });
  const detalles = await Promise.all(busqueda.items.map(t =>
    pedir<DetalleServidor>(`/api/vacantes/${t.id}`, { sinToken: true }).catch(() => null)));
  return detalles.filter((d): d is DetalleServidor => d !== null).map(desdeDetalle);
}

/** HU-03.01 y HU-03.02: publica la vacante (RN-02 se valida también en el servidor). */
export async function publicarVacante(datos: NuevaVacante, idsPorNombre: Map<string, string>): Promise<Vacante> {
  const habilidades = datos.habilidades.map(h => {
    const habilidadId = idsPorNombre.get(h.nombre);
    if (!habilidadId) throw new Error(`La habilidad «${h.nombre}» no está en el catálogo.`);
    return { habilidadId, nivel: NIVEL_A_SERVIDOR[h.nivel], esRequerida: !h.deseable };
  });
  const creada = await pedir<{ id: string }>('/api/vacantes', {
    metodo: 'POST',
    cuerpo: {
      titulo: datos.titulo, descripcion: datos.descripcion,
      actividades: datos.responsabilidades.join('\n') || null, beneficios: datos.prestaciones.join('\n') || null,
      salarioMin: datos.salarioMinimo, salarioMax: datos.salarioMaximo, tipoSalario: datos.tipoSalario,
      modalidad: MODALIDAD_A_SERVIDOR[datos.modalidad], jornada: datos.jornada, ubicacion: datos.ubicacion, habilidades
    }
  });
  return desdeDetalle(await pedir<DetalleServidor>(`/api/vacantes/${creada.id}`, { sinToken: true }));
}

/** Propone una habilidad que no está en el catálogo; queda pendiente de un administrador. */
export const proponerHabilidad = (nombre: string, categoria: string) =>
  pedir<PropuestaHabilidad>('/api/habilidades/propuestas', { metodo: 'POST', cuerpo: { nombre, categoria } });

/** Propuestas de la persona que inició sesión. */
export const misPropuestas = () => pedir<PropuestaHabilidad[]>('/api/habilidades/propuestas/mias');

/** Administrador: propuestas en espera. */
export const propuestasPendientes = () => pedir<PropuestaHabilidad[]>('/api/habilidades/pendientes');

/** Administrador: aprueba (puede corregir nombre y categoría) o rechaza. */
export const aprobarHabilidad = (id: string, nombre: string, categoria: string) =>
  pedir<PropuestaHabilidad>(`/api/habilidades/${id}/aprobar`, { metodo: 'POST', cuerpo: { nombre, categoria } });
/** HU-08.03: el rechazo exige un motivo de 5 a 500 caracteres; queda en vacantes.bitacora_moderacion. */
export const rechazarHabilidad = (id: string, motivo: string) =>
  pedir<PropuestaHabilidad>(`/api/habilidades/${id}/rechazar`, { metodo: 'POST', cuerpo: { motivo } });

/** HU-08.03 c4: registro inmutable de decisiones del administrador. */
export interface DecisionModeracion { id: string; entidadId: string; accion: string; motivo: string; fecha: string; }
export const bitacoraHabilidades = () => pedir<DecisionModeracion[]>('/api/habilidades/bitacora');

/** HU-08.03 c1: habilidades ya decididas, para poner nombre a la bitácora.
 * (`?estado=` vacío llega como null y el servidor lo toma como «Pendiente», por eso se piden por separado.) */
export const habilidadesModeradas = async () => (await Promise.all(['Aprobada', 'Rechazada'].map(estado =>
  pedir<PropuestaHabilidad[]>(`/api/habilidades/moderacion?estado=${estado}`)))).flat();

/** HU-03.03 c3: suma 30 días a la vigencia (desde hoy o desde la fecha de vencimiento, la que sea mayor). */
export const renovarVacante = (id: string) => pedir<void>(`/api/vacantes/${id}/renovar`, { metodo: 'POST' });

/** HU-03.03: cierre manual. Las postulaciones pendientes pasan a «No seleccionado» (RN-04). */
export const cerrarVacante = (id: string) => pedir<void>(`/api/vacantes/${id}/cerrar`, { metodo: 'POST' });

/** HU-08.02: motivos que acepta Vacantes (ReglasReporteVacante.MotivosValidos). */
export const MOTIVOS_REPORTE = { PideDinero: 'Me piden dinero o pagos', VacanteFalsa: 'La vacante parece falsa', Discriminatoria: 'Es discriminatoria', Otro: 'Otro motivo' } as const;
export type MotivoReporte = keyof typeof MOTIVOS_REPORTE;

/** HU-08.02: candidato o reclutador reporta una vacante; con 3 reportes distintos se oculta para revisión. */
export const reportarVacante = (id: string, motivoTipo: MotivoReporte, detalle: string) =>
  pedir<unknown>(`/api/vacantes/${id}/reportes`, { metodo: 'POST', cuerpo: { motivoTipo, detalle: detalle.trim() || null } });

/** HU-08.03: vacantes reportadas para el administrador. */
export interface VacanteReportada {
  id: string; titulo: string; nombreEmpresa: string; salarioMin: number; salarioMax: number; modalidad: string; ubicacion: string;
  estado: string; totalReportes: number; motivosReporte: string[]; ultimoReporteEn: string | null; creadaEn: string;
}
/** Sin estado: las ocultas por reportes (pendientes de decisión). */
export const vacantesReportadas = () => pedir<VacanteReportada[]>('/api/vacantes/moderacion');

/** Aprobar: vuelve a publicarse (motivo opcional). Cerrar: motivo obligatorio; los candidatos pendientes reciben respuesta. */
export const moderarVacante = (id: string, aprobar: boolean, motivo: string) =>
  pedir<unknown>(`/api/vacantes/moderacion/${id}/${aprobar ? 'aprobar' : 'rechazar'}`, { metodo: 'POST', cuerpo: { motivo: motivo.trim() || null } });

/** HU-04.01 c1–c2: ids de las vacantes que encuentra la búsqueda de texto completo de Vacantes
 * (título y descripción, sin importar acentos: «tecnico» encuentra «Técnico»). */
export async function buscarIdsPorTexto(texto: string): Promise<Set<string>> {
  const r = await pedir<BusquedaServidor>(`/api/vacantes?texto=${encodeURIComponent(texto.trim())}&tamanoPagina=50`, { sinToken: true });
  return new Set(r.items.map(v => v.id));
}
