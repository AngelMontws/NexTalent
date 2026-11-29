/**
 * NexTalent — autenticacion
 * Inicio de sesión y registro con Identidad (Backend 1), por el gateway en /api/auth.
 * POST /api/auth/login { email, password } → 200 { accessToken } (Identidad, #63).
 */
import { ErrorApi, mensajeDeError, pedir } from './cliente';
import * as apiPerfil from './perfil';
import { crearSesion, guardarSesion, type Sesion } from './sesion';

interface RespuestaLogin { accessToken?: string; token?: string; }

export async function iniciarSesion(correo: string, contrasena: string): Promise<Sesion> {
  let respuesta: RespuestaLogin;
  try {
    respuesta = await pedir<RespuestaLogin>('/api/auth/login', { metodo: 'POST', cuerpo: { email: correo, password: contrasena }, sinToken: true });
  } catch (error) {
    if (error instanceof ErrorApi && (error.estado === 400 || error.estado === 401)) {
      throw new ErrorApi(error.estado, 'Correo o contraseña incorrectos.');
    }
    if (error instanceof ErrorApi && error.estado === 404) {
      throw new ErrorApi(404, 'El inicio de sesión todavía no está disponible en el servidor.');
    }
    throw error;
  }

  const token = respuesta.accessToken ?? respuesta.token;
  const sesion = token ? crearSesion(token, correo) : null;
  if (!sesion) throw new ErrorApi(403, 'Esta cuenta no tiene acceso a esta aplicación.');
  return sesion;
}

/** Datos del registro de candidato (HU-01.01). El celular se vincula después, con código, en "Mi cuenta". */
export interface DatosRegistro {
  email: string; password: string; nombres: string; apellidoPaterno: string; apellidoMaterno: string;
  edad: number; ocupacion: string; curp: string; calle: string; numeroExterior: string; colonia: string;
  municipio: string; entidadFederativa: string; codigoPostal: string;
}

/**
 * HU-01.01 en tres pasos:
 * 1) POST /api/auth/registro crea la cuenta (Identidad guarda la fecha y versión del aviso de privacidad).
 * 2) Se inicia sesión.
 * 3) PUT /api/perfil/me guarda nombre completo, edad, ocupación, CURP y domicilio.
 * Si el paso 3 falla (por ejemplo, CURP repetida), la cuenta ya existe: se entra igual y se avisa qué corregir.
 */
export async function registrarCandidato(datos: DatosRegistro): Promise<{ sesion: Sesion; aviso: string | null }> {
  const nombre = [datos.nombres, datos.apellidoPaterno, datos.apellidoMaterno].filter(Boolean).join(' ');
  try {
    await pedir<unknown>('/api/auth/registro', {
      metodo: 'POST', sinToken: true,
      cuerpo: { email: datos.email, password: datos.password, rol: 'Candidato', nombre }
    });
  } catch (error) {
    if (error instanceof ErrorApi && error.estado === 409) {
      throw new ErrorApi(409, 'Este correo ya tiene una cuenta. Inicia sesión con él.');
    }
    throw error;
  }

  const sesion = await iniciarSesion(datos.email, datos.password);
  // El PUT necesita el token: se guarda la sesión antes (ProveedorAplicacion la vuelve a guardar al entrar).
  guardarSesion(sesion);
  try {
    const actual = await apiPerfil.obtenerMiPerfil();
    await apiPerfil.guardarMiPerfil(actual, {
      nombrePila: datos.nombres, apellidoPaterno: datos.apellidoPaterno, apellidoMaterno: datos.apellidoMaterno,
      edad: String(datos.edad), titulo: datos.ocupacion,
      ubicacion: [datos.municipio, datos.entidadFederativa].filter(Boolean).join(', '),
      curp: datos.curp, calle: datos.calle, numeroExterior: datos.numeroExterior, colonia: datos.colonia,
      municipio: datos.municipio, entidadFederativa: datos.entidadFederativa, codigoPostal: datos.codigoPostal
    }, new Map());
    return { sesion, aviso: `Cuenta creada. ${AVISO_VERIFICACION} Agrega al menos 3 habilidades y vincula tu WhatsApp en «Mi cuenta» para postularte.` };
  } catch (error) {
    return { sesion, aviso: `Tu cuenta se creó, pero no pudimos guardar tus datos: ${mensajeDeError(error)} Corrígelos en «Mi cuenta».` };
  }
}

/** HU-01.01 c3: resultado de abrir el enlace del correo. */
export type ResultadoVerificacion = 'verificado' | 'usado' | 'expirado' | 'invalido';

/** GET /api/auth/verificar?token=: 200 verificado, 409 ya usado, 410 expirado (24 h), 400 inválido. */
export async function verificarCorreo(token: string): Promise<ResultadoVerificacion> {
  try {
    await pedir<unknown>(`/api/auth/verificar?token=${encodeURIComponent(token)}`, { sinToken: true });
    return 'verificado';
  } catch (error) {
    if (error instanceof ErrorApi) {
      if (error.estado === 409) return 'usado';
      if (error.estado === 410) return 'expirado';
      if (error.estado === 400) return 'invalido';
    }
    throw error;
  }
}

/** Pide un enlace nuevo. La respuesta es neutra: no revela si la cuenta existe. */
export const reenviarVerificacion = (email: string) =>
  pedir<unknown>('/api/auth/verificar/reenviar', { metodo: 'POST', cuerpo: { email }, sinToken: true });

/** Se agrega al aviso de bienvenida después de registrarse. */
export const AVISO_VERIFICACION = 'Te enviamos un enlace a tu correo para confirmarlo; vence en 24 horas.';
