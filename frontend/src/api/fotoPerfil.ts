/**
 * NexTalent — fotoPerfil
 * Foto de perfil del candidato o del reclutador, guardada en Identidad (identidad.foto_usuario).
 * Antes de subirla se recorta a un cuadrado de 256 px y se comprime, así casi siempre pesa menos de 30 KB.
 */
import { pedir } from './cliente';

/** Peso máximo del archivo que la persona elige. */
export const TAMANO_MAXIMO_ARCHIVO_FOTO = 300 * 1024;
/** Peso máximo de la imagen ya comprimida (el servidor rechaza más de 100 KB). */
export const TAMANO_MAXIMO_FOTO = 100 * 1024;
const LADO_FOTO = 256;
const TIPOS_PERMITIDOS = ['image/jpeg', 'image/png', 'image/webp'];

export async function obtenerFoto(): Promise<string> {
  const respuesta = await pedir<{ datos: string } | undefined>('/api/cuenta/foto');
  return respuesta?.datos ?? '';
}

export async function guardarFoto(datos: string): Promise<string> {
  const respuesta = await pedir<{ datos: string }>('/api/cuenta/foto', { metodo: 'PUT', cuerpo: { datos } });
  return respuesta.datos;
}

export async function quitarFoto(): Promise<void> {
  await pedir<void>('/api/cuenta/foto', { metodo: 'DELETE' });
}

/** Revisa tipo y peso del archivo elegido; devuelve el motivo si no sirve. */
export function validarArchivoFoto(archivo: File): string | null {
  if (!TIPOS_PERMITIDOS.includes(archivo.type)) return 'Selecciona una imagen JPG, PNG o WebP.';
  if (archivo.size > TAMANO_MAXIMO_ARCHIVO_FOTO) return 'La foto debe pesar máximo 300 KB.';
  return null;
}

const bytesDeDataUrl = (dataUrl: string) => Math.ceil((dataUrl.length - dataUrl.indexOf(',') - 1) * 3 / 4);

/** Recorta al centro, reduce a 256×256 y comprime (JPEG) hasta quedar por debajo del límite. */
export async function comprimirFoto(archivo: File): Promise<string> {
  const url = URL.createObjectURL(archivo);
  try {
    const imagen = await new Promise<HTMLImageElement>((resolver, rechazar) => {
      const elemento = new Image();
      elemento.onload = () => resolver(elemento);
      elemento.onerror = () => rechazar(new Error('No se pudo leer la imagen.'));
      elemento.src = url;
    });
    const lado = Math.min(imagen.naturalWidth, imagen.naturalHeight);
    const lienzo = document.createElement('canvas');
    lienzo.width = LADO_FOTO;
    lienzo.height = LADO_FOTO;
    const contexto = lienzo.getContext('2d');
    if (!contexto || lado === 0) throw new Error('No se pudo procesar la imagen.');
    contexto.fillStyle = '#FFFFFF';
    contexto.fillRect(0, 0, LADO_FOTO, LADO_FOTO);
    contexto.drawImage(imagen, (imagen.naturalWidth - lado) / 2, (imagen.naturalHeight - lado) / 2, lado, lado, 0, 0, LADO_FOTO, LADO_FOTO);
    for (const calidad of [0.82, 0.7, 0.55, 0.4]) {
      const datos = lienzo.toDataURL('image/jpeg', calidad);
      if (bytesDeDataUrl(datos) <= TAMANO_MAXIMO_FOTO) return datos;
    }
    throw new Error('La foto sigue siendo muy pesada. Elige otra imagen.');
  } finally {
    URL.revokeObjectURL(url);
  }
}
