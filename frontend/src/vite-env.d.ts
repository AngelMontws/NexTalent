/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** 'true' muestra el simulador de WhatsApp en la compilación de producción (solo demo). */
  readonly VITE_SIMULADOR_WHATSAPP?: string;
}
