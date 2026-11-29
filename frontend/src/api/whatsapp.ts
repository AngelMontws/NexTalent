/**
 * NexTalent — whatsapp
 * Vinculación del número con código de 6 dígitos (HU-07.01) en Notificaciones, por el gateway en /whatsapp.
 */
import { pedir } from './cliente';

/** El simulador (WhatsApp y correo) solo existe con ASPNETCORE_ENVIRONMENT=Development. En `vite dev` siempre se muestra;
 * en la imagen de Docker se activa con VITE_SIMULADOR_WHATSAPP=true (el compose lo hace, igual que el backend). */
export const SIMULADOR = import.meta.env.DEV || import.meta.env.VITE_SIMULADOR_WHATSAPP === 'true';

interface Respuesta { exito: boolean; mensaje: string; }
export interface MensajeSimulado { id: string; telefono: string; plantilla: string; texto: string; }

/** Envía el código al número. Sin consentimiento, el servidor no manda nada. */
export const solicitarCodigo = (numero: string, aceptaAvisos: boolean) =>
  pedir<Respuesta>('/whatsapp/vincular', { metodo: 'POST', cuerpo: { numero, aceptaAvisos } });

/** Si el número ya está vinculado (para mostrarlo al volver a "Mi cuenta"). */
export type FrecuenciaAlertas = 'Diaria' | 'Semanal' | 'Ninguna';
export const estadoVinculacion = () => pedir<{ vinculado: boolean; numero: string | null; frecuenciaAlertas: FrecuenciaAlertas }>('/whatsapp/vinculacion');

/** HU-07.02: frecuencia de las alertas de vacantes (requiere WhatsApp vinculado). */
export const cambiarFrecuencia = (frecuencia: FrecuenciaAlertas) =>
  pedir<{ frecuencia: FrecuenciaAlertas }>('/whatsapp/alertas', { metodo: 'PUT', cuerpo: { frecuencia } });

/** SOLO DESARROLLO: manda ya la alerta P-01 y simula tocar un botón «Postularme». */
export const enviarAlertaSimulada = () => pedir<{ enviadas: number; mensaje: string }>('/whatsapp/simulador/alertas', { metodo: 'POST' });
export const tocarBotonSimulado = (idAlerta: string, boton: string) =>
  pedir<unknown>('/whatsapp/simulador/boton', { metodo: 'POST', cuerpo: { idAlerta, boton } });

export const verificarCodigo = (codigo: string) =>
  pedir<Respuesta>('/whatsapp/verificar', { metodo: 'POST', cuerpo: { codigo } });

/** SOLO DESARROLLO: lo que el simulador "envió" a tus números (para leer el código en la demo). */
export const mensajesSimulador = () => pedir<MensajeSimulado[]>('/whatsapp/simulador');

/** SOLO DESARROLLO: correos simulados que recibió quien inició sesión (p. ej. el enlace de verificación). */
export interface CorreoSimulado { id: string; asunto: string; texto: string; enviadoEn: string; }
export const correosSimulados = () => pedir<CorreoSimulado[]>('/whatsapp/simulador/correos');
