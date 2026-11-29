/**
 * NexTalent — datos
 * Herramientas para fechas, salarios, estados y coincidencia de habilidades.
 * Los nombres propios están en español; React, HTML y Tailwind mantienen su sintaxis oficial.
 */
import type { Vacante, Habilidad } from './tipos';

/** Convierte un número en importe mexicano con separadores. */
export const formatearSalario = (valor: number) => new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN', maximumFractionDigits: 0 }).format(valor);
/** Obtiene una fecha anterior a hoy. */
export const haceDias = (dias: number) => new Date(Date.now() - dias * 86_400_000).toISOString();
/** Obtiene una fecha futura. */
export const dentroDeDias = (dias: number) => new Date(Date.now() + dias * 86_400_000).toISOString();
/** Muestra una fecha en formato breve español. */
export const formatearFecha = (fecha: string) => new Intl.DateTimeFormat('es-MX', { day: 'numeric', month: 'short', year: 'numeric' }).format(new Date(fecha));
/** Devuelve únicamente direcciones HTTP o HTTPS seguras para enlaces externos. */
export const validarEnlaceEmpresa = (texto?: string): string | null => {
  if (!texto?.trim()) return null;
  try {
    const url = new URL(texto.trim());
    return (url.protocol === 'https:' || url.protocol === 'http:') && url.hostname.includes('.') ? url.href : null;
  } catch { return null; }
};
/** Calcula la antigüedad del estado actual. */
export const diasEnEtapa = (fecha: string) => Math.max(0, Math.floor((Date.now() - new Date(fecha).getTime()) / 86_400_000));
/** Verifica que la vacante siga activa y no haya caducado. */
export const estaDisponible = (vacante: Vacante) => vacante.activa && new Date(vacante.fechaVencimiento).getTime() >= Date.now();
/** Secuencia principal del seguimiento de una postulación. */
export const ETAPAS_POSTULACION = ['Enviada', 'Vista', 'En revisión', 'Entrevista', 'Oferta / Contratado'] as const;
/** Incluye también resultados finales de contratación o descarte. */
export const TODOS_LOS_ESTADOS = [...ETAPAS_POSTULACION, 'No seleccionado'] as const;

/** Compara las habilidades y calcula el porcentaje de coincidencia. */
export const calcularCoincidencia = (vacante: Vacante, habilidades: Habilidad[]) => {
  const niveles = { 'Básico': 1, 'Intermedio': 2, 'Avanzado': 3 };
  // RN-03: solo cuentan las requeridas; las deseables no cambian el porcentaje (igual que Postulaciones).
  const requeridas = vacante.habilidades.filter(requisito => !requisito.deseable);
  const presentes = requeridas.filter(requisito =>
    habilidades.some(habilidad => habilidad.nombre.toLowerCase() === requisito.nombre.toLowerCase()
      && niveles[habilidad.nivel] >= niveles[requisito.nivel]));
  return { porcentaje: Math.round((presentes.length / Math.max(1, requeridas.length)) * 100),
    coincidentes: presentes.length, total: requeridas.length };
};
