/**
 * NexTalent — perfil
 * Perfil del candidato en Identidad (Backend 1), por el gateway en /api/perfil.
 * GET/PUT /api/perfil/me: el propio candidato. GET /api/perfil/{id}: el reclutador ve a un candidato.
 * CURP y domicilio solo los recibe y los ve el propio candidato (objeto sensibles).
 */
import { pedir } from './cliente';
import type { NivelHabilidad, PerfilUsuario } from '../tipos';

interface HabilidadPerfilServidor { habilidadId: string; nivel: number; nivelNombre: string; }
export interface PerfilServidor {
  candidatoId: string; nombres: string; apellidoPaterno: string; apellidoMaterno: string | null;
  edad: number | null; ocupacion: string | null; ubicacion: string | null;
  salarioEsperado: number | null; modalidadPreferida: string | null; completitudPct: number; version: number;
  habilidades: HabilidadPerfilServidor[];
  sensibles: {
    curp: string | null; calle: string | null; numeroExterior: string | null; colonia: string | null;
    municipioAlcaldia: string | null; estadoMx: string | null; codigoPostal: string | null;
  } | null;
}

const NIVEL_A_PANTALLA: Record<string, NivelHabilidad> = { Basico: 'Básico', Intermedio: 'Intermedio', Avanzado: 'Avanzado' };
const NIVEL_A_SERVIDOR: Record<NivelHabilidad, number> = { 'Básico': 1, Intermedio: 2, Avanzado: 3 };

export const nombreCompleto = (p: Pick<PerfilServidor, 'nombres' | 'apellidoPaterno' | 'apellidoMaterno'>) =>
  [p.nombres, p.apellidoPaterno, p.apellidoMaterno].filter(Boolean).join(' ').trim();

/** Convierte el perfil del servidor a los campos de pantalla. nombreHabilidad traduce el GUID con el catálogo. */
export function aPantalla(p: PerfilServidor, nombreHabilidad: (id: string) => string): Partial<PerfilUsuario> {
  return {
    nombre: nombreCompleto(p), nombrePila: p.nombres, apellidoPaterno: p.apellidoPaterno, apellidoMaterno: p.apellidoMaterno ?? '',
    edad: p.edad != null ? String(p.edad) : '', titulo: p.ocupacion ?? '', ubicacion: p.ubicacion ?? '',
    habilidades: p.habilidades.map(h => ({ nombre: nombreHabilidad(h.habilidadId), nivel: NIVEL_A_PANTALLA[h.nivelNombre] ?? 'Básico' })),
    curp: p.sensibles?.curp ?? '', calle: p.sensibles?.calle ?? '', numeroExterior: p.sensibles?.numeroExterior ?? '',
    colonia: p.sensibles?.colonia ?? '', municipio: p.sensibles?.municipioAlcaldia ?? '',
    entidadFederativa: p.sensibles?.estadoMx ?? '', codigoPostal: p.sensibles?.codigoPostal ?? ''
  };
}

export const obtenerMiPerfil = () => pedir<PerfilServidor>('/api/perfil/me');

/** Perfil público de un candidato, para el reclutador. */
export const obtenerPerfilCandidato = (idCandidato: string) => pedir<PerfilServidor>(`/api/perfil/${idCandidato}`);

/**
 * Guarda los datos del formulario, el domicilio y las habilidades (HU-02.01).
 * Si no vienen habilidades, se reenvían las que ya tiene el servidor para no borrarlas.
 */
export function guardarMiPerfil(actual: PerfilServidor, datos: Partial<PerfilUsuario>, idsPorNombre: Map<string, string>): Promise<PerfilServidor> {
  const edad = datos.edad ? Number(datos.edad) : null;
  return pedir<PerfilServidor>('/api/perfil/me', {
    metodo: 'PUT',
    cuerpo: {
      nombres: datos.nombrePila ?? actual.nombres,
      apellidoPaterno: datos.apellidoPaterno ?? actual.apellidoPaterno,
      apellidoMaterno: datos.apellidoMaterno || null,
      edad: Number.isFinite(edad) ? edad : null,
      ocupacion: (datos.titulo ?? actual.ocupacion) || null,
      ubicacion: (datos.ubicacion ?? actual.ubicacion) || null,
      salarioEsperado: actual.salarioEsperado,
      modalidadPreferida: actual.modalidadPreferida,
      habilidades: datos.habilidades
        ? datos.habilidades.filter(h => idsPorNombre.has(h.nombre)).map(h => ({ habilidadId: idsPorNombre.get(h.nombre), nivel: NIVEL_A_SERVIDOR[h.nivel] }))
        : actual.habilidades.map(h => ({ habilidadId: h.habilidadId, nivel: h.nivel })),
      // Sin el objeto, Identidad no toca CURP ni domicilio; solo se manda si el formulario los trae.
      sensibles: 'curp' in datos ? {
        curp: datos.curp?.trim().toUpperCase() || null, calle: datos.calle || null, numeroExterior: datos.numeroExterior || null,
        colonia: datos.colonia || null, municipioAlcaldia: datos.municipio || null, estadoMx: datos.entidadFederativa || null,
        codigoPostal: datos.codigoPostal || null
      } : null
    }
  });
}
