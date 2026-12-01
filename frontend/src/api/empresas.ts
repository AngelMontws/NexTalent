/**
 * NexTalent — empresas
 * Registro de empresa con RFC (HU-01.02) y verificación por el administrador (HU-08.01), en Identidad (/api/empresas).
 */
import { ErrorApi, pedir } from './cliente';
import { guardarSesion, type Sesion } from './sesion';
import { AVISO_VERIFICACION, iniciarSesion } from './autenticacion';

export type EstadoEmpresa = 'Pendiente' | 'Aprobada' | 'Rechazada';

/** La empresa del reclutador que inició sesión. Solo puede publicar si está Aprobada y él está aprobado. */
export interface MiEmpresa {
  empresaId: string; nombre: string; rfc: string; estado: EstadoEmpresa; verificada: boolean;
  reclutadorAprobado: boolean; motivo: string | null;
  nombreContacto?: string | null; sitioWeb?: string | null;
}

export interface EmpresaEnCola {
  empresaId: string; nombre: string; rfc: string; estado: EstadoEmpresa; creadaEn: string;
  reclutadores: string[]; ultimoMotivo: string | null;
}

export interface DatosRegistroEmpresa { rfc: string; nombreEmpresa: string; nombreContacto: string; email: string; password: string; }

/** RFC de persona moral (12) o física (13): letras, fecha AAMMDD y homoclave. Igual que Identidad. */
export const FORMATO_RFC = /^[A-ZÑ&]{3,4}\d{6}[A-Z\d]{3}$/;

/** Crea la empresa (o se une a una que ya existe por RFC) y entra con la cuenta nueva. */
export async function registrarEmpresa(datos: DatosRegistroEmpresa): Promise<{ sesion: Sesion; aviso: string }> {
  let respuesta: { nueva: boolean; nombre: string };
  try {
    respuesta = await pedir('/api/empresas/registro', { metodo: 'POST', cuerpo: datos, sinToken: true });
  } catch (error) {
    if (error instanceof ErrorApi && error.estado === 409) throw new ErrorApi(409, 'Este correo ya tiene una cuenta. Inicia sesión con él.');
    throw error;
  }
  const sesion = await iniciarSesion(datos.email, datos.password);
  guardarSesion(sesion);
  return {
    sesion,
    aviso: respuesta.nueva
      ? `Registramos «${respuesta.nombre}». Un administrador la revisará; mientras tanto puedes preparar vacantes, pero no publicarlas. ${AVISO_VERIFICACION}`
      : `Te uniste a «${respuesta.nombre}». Un reclutador ya aprobado de tu empresa debe aceptarte (desde su «Mi cuenta») antes de que puedas publicar. ${AVISO_VERIFICACION}`
  };
}

export const miEmpresa = () => pedir<MiEmpresa>('/api/empresas/mia');

export const actualizarMiEmpresa = (datos: { nombreContacto: string; nombreEmpresa: string; sitioWeb?: string | null }) =>
  pedir<MiEmpresa>('/api/empresas/mia', { metodo: 'PUT', cuerpo: datos });

/** Administrador: cola de verificación, de la más antigua a la más reciente. estado vacío = todas. */
export const listarEmpresas = (estado: EstadoEmpresa | '') =>
  pedir<EmpresaEnCola[]>(`/api/empresas?estado=${encodeURIComponent(estado)}`);

export const decidirEmpresa = (id: string, aprobar: boolean, motivo: string) =>
  pedir<void>(`/api/empresas/${id}/${aprobar ? 'aprobar' : 'rechazar'}`, { metodo: 'POST', cuerpo: { motivo } });

/** HU-01.02 c2: reclutadores de mi empresa (solo si yo ya estoy aprobado). */
export interface ReclutadorDeEmpresa { usuarioId: string; nombreContacto: string; email: string; aprobadoEmpresa: boolean; }
export const reclutadoresDeMiEmpresa = () => pedir<ReclutadorDeEmpresa[]>('/api/empresas/mia/reclutadores');
export const aprobarReclutador = (usuarioId: string) =>
  pedir<unknown>(`/api/empresas/mia/reclutadores/${usuarioId}/aprobar`, { metodo: 'POST' });
