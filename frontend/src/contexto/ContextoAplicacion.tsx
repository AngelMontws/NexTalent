/**
 * NexTalent — ContextoAplicacion
 * Guarda la sesión y el estado compartido de vacantes, postulaciones, perfiles y avisos.
 * Las postulaciones vienen de Postulaciones (Backend 2) y se actualizan solas por SignalR.
 * Vacantes y el catálogo vienen de Vacantes; el perfil del candidato, de Identidad (Backend 1).
 * En el navegador solo quedan las preferencias que el servidor todavía no guarda (WhatsApp, foto).
 */
import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import * as apiPerfil from '../api/perfil';
import * as apiFoto from '../api/fotoPerfil';
import * as apiEmpresas from '../api/empresas';
import * as apiVacantes from '../api/vacantes';
import { ErrorApi, mensajeDeError, registrarAlVencerSesion } from '../api/cliente';
import * as apiNotificaciones from '../api/notificaciones';
import * as apiPostulaciones from '../api/postulaciones';
import { borrarSesion, guardarSesion, leerSesionGuardada, type Sesion } from '../api/sesion';
import type { Postulacion, EstadoPostulacion, Vacante, NuevaVacante, PerfilUsuario, NotificacionReclutador, PreferenciasReclutador } from '../tipos';

/** Establece la estructura de datos de EstadoAplicacion. */
interface EstadoAplicacion {
  sesion: Sesion | null;
  entrar: (sesion: Sesion) => void;
  salir: () => void;
  vacantes: Vacante[];
  /** Todas las vacantes de la empresa del reclutador (incluye cerradas y caducadas para REC-01 y REC-19). */
  vacantesReclutador: Vacante[];
  /** Nombres del catálogo de habilidades aprobadas, en orden alfabético. */
  catalogoHabilidades: string[];
  /** Categorías que ya usa el catálogo (para proponer una habilidad). */
  categoriasHabilidades: string[];
  /** Vuelve a pedir catálogo y vacantes (por ejemplo, después de aprobar una habilidad). */
  recargarCatalogo: () => Promise<void>;
  /** Vuelve a pedir el perfil del candidato (por ejemplo, después de subir su CV). */
  recargarPerfil: () => Promise<void>;
  postulaciones: Postulacion[];
  cargandoPostulaciones: boolean;
  perfil: PerfilUsuario;
  /** Identificador de la cuenta actual (sub del JWT). */
  idCandidatoActual: string;
  /** Empresa del reclutador (empresa_id del JWT). */
  idEmpresaActual: string | null;
  /** HU-01.02: estado de verificación de la empresa del reclutador (null mientras carga o si no es reclutador). */
  empresaReclutador: apiEmpresas.MiEmpresa | null;
  /** alCerrada: la vacante cerró mientras la veía (HU-05.01 c3: se le sugieren similares). */
  postular: (idVacante: string, alCerrada?: () => void) => Promise<string | null>;
  /** Devuelve true si la vacante quedó publicada. */
  publicar: (datos: NuevaVacante) => Promise<boolean>;
  moverPostulaciones: (idsPostulaciones: string[], estado: EstadoPostulacion, motivo?: string, mensajeCandidato?: string) => Promise<void>;
  abrirPerfilCandidato: (idPostulacion: string) => Promise<void>;
  actualizarPerfil: (siguiente: Partial<PerfilUsuario>) => void;
  guardarPerfil: (siguiente: Partial<PerfilUsuario>) => Promise<boolean>;
  preferenciasReclutador: PreferenciasReclutador;
  actualizarPreferenciasReclutador: (siguiente: Partial<PreferenciasReclutador>) => Promise<boolean>;
  notificacionesReclutador: NotificacionReclutador[];
  marcarNotificacionesLeidas: () => void;
  marcarNotificacionLeida: (identificador: string) => void;
  avisoTemporal: string | null;
  notificar: (mensaje: string) => void;
  /** Guarda (o quita, con '') la foto de perfil en Identidad. */
  cambiarFoto: (datos: string) => Promise<boolean>;
}
const ContextoAplicacion = createContext<EstadoAplicacion | null>(null);

/** Clave local de los datos de perfil no sensibles, por cuenta (hasta que exista la API de perfiles). */
const CLAVE_PERFILES = 'nextalent-perfiles-locales';
const CLAVE_RECLUTADORES = 'nextalent-preferencias-reclutador';

const leerJson = <T,>(clave: string, valor: T): T => {
  try { const guardado = localStorage.getItem(clave); return guardado ? JSON.parse(guardado) as T : valor; } catch { return valor; }
};
const guardarJson = (clave: string, valor: unknown) => {
  try { localStorage.setItem(clave, JSON.stringify(valor)); } catch { /* El navegador puede bloquear el almacenamiento local. */ }
};
/** Nombre provisional a partir del correo, mientras llega el perfil de Identidad. */
const nombreDesdeCorreo = (correo: string) => correo.split('@')[0].replace(/[._-]+/g, ' ').replace(/\b\w/g, letra => letra.toUpperCase()) || 'Usuario';

/** Comparte los datos y las acciones con todas las pantallas. */
export function ProveedorAplicacion({ children }: { children: ReactNode; }) {
  const [sesion, establecerSesion] = useState<Sesion | null>(leerSesionGuardada);
  const [vacantes, establecerVacantes] = useState<Vacante[]>([]);
  const [vacantesReclutador, establecerVacantesReclutador] = useState<Vacante[]>([]);
  const [habilidades, establecerHabilidades] = useState<apiVacantes.HabilidadServidor[]>([]);
  const [postulaciones, establecerPostulaciones] = useState<Postulacion[]>([]);
  const [cargandoPostulaciones, establecerCargando] = useState(false);
  const [perfilServidor, establecerPerfilServidor] = useState<apiPerfil.PerfilServidor | null>(null);
  const [empresaReclutador, establecerEmpresaReclutador] = useState<apiEmpresas.MiEmpresa | null>(null);
  const [perfilesLocales, establecerPerfilesLocales] = useState<Record<string, Partial<PerfilUsuario>>>(() => leerJson(CLAVE_PERFILES, {}));
  const [reclutadoresLocales, establecerReclutadoresLocales] = useState<Record<string, Partial<PreferenciasReclutador>>>(() => leerJson(CLAVE_RECLUTADORES, {}));
  const [notificacionesReclutador, establecerNotificacionesReclutador] = useState<NotificacionReclutador[]>([]);
  const [avisoTemporal, establecerAvisoTemporal] = useState<string | null>(null);
  /** Foto de perfil guardada en Identidad (data URL, '' si no tiene). */
  const [fotoPerfil, establecerFotoPerfil] = useState('');

  const catalogoHabilidades = useMemo(() => habilidades.map(h => h.nombre), [habilidades]);
  const categoriasHabilidades = useMemo(() => [...new Set(habilidades.map(h => h.categoria))].sort((a, b) => a.localeCompare(b, 'es')), [habilidades]);
  const idCandidatoActual = sesion?.idUsuario ?? '';
  const idEmpresaActual = sesion?.idEmpresa ?? null;
  const empresaActual = vacantes.find(v => v.idEmpresa === idEmpresaActual)?.empresa ?? 'Mi empresa';

  const notificar = useCallback((mensaje: string) => establecerAvisoTemporal(mensaje), []);
  useEffect(() => { if (!avisoTemporal) return; const temporizador = window.setTimeout(() => establecerAvisoTemporal(null), 4400); return () => window.clearTimeout(temporizador); }, [avisoTemporal]);
  useEffect(() => guardarJson(CLAVE_PERFILES, perfilesLocales), [perfilesLocales]);
  useEffect(() => guardarJson(CLAVE_RECLUTADORES, reclutadoresLocales), [reclutadoresLocales]);

  /**
   * Perfil en pantalla: lo que diga Identidad manda sobre lo guardado en el navegador.
   * Depende de habilidades para traducir los GUID a nombres en cuanto llega el catálogo.
   */
  const perfil: PerfilUsuario = useMemo(() => ({
    identificador: idCandidatoActual, correo: sesion?.correo ?? '', celular: '', ubicacion: '', titulo: '',
    habilidades: [], aceptaWhatsapp: false, nombre: sesion ? nombreDesdeCorreo(sesion.correo) : '',
    ...(perfilesLocales[idCandidatoActual] ?? {}),
    ...(perfilServidor ? apiPerfil.aPantalla(perfilServidor, apiVacantes.nombreDeHabilidad) : {}),
    datosFotografia: fotoPerfil
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }), [sesion, idCandidatoActual, perfilesLocales, perfilServidor, habilidades, fotoPerfil]);

  /** La foto vive en Identidad: se pide al iniciar sesión (candidato o reclutador). */
  useEffect(() => {
    establecerFotoPerfil('');
    if (sesion?.rol !== 'candidato' && sesion?.rol !== 'reclutador') return;
    let vigente = true;
    apiFoto.obtenerFoto().then(datos => { if (vigente) establecerFotoPerfil(datos); }).catch(() => { /* Sin foto. */ });
    return () => { vigente = false; };
  }, [sesion]);

  const cambiarFoto = useCallback(async (datos: string): Promise<boolean> => {
    try {
      if (datos) establecerFotoPerfil(await apiFoto.guardarFoto(datos));
      else { await apiFoto.quitarFoto(); establecerFotoPerfil(''); }
      notificar(datos ? 'Foto de perfil guardada' : 'Foto de perfil eliminada');
      return true;
    } catch (error) {
      notificar(mensajeDeError(error));
      return false;
    }
  }, [notificar]);

  const entrar = useCallback((nueva: Sesion) => { guardarSesion(nueva); establecerSesion(nueva); }, []);
  const salir = useCallback(() => {
    borrarSesion(); establecerSesion(null); establecerPostulaciones([]); establecerNotificacionesReclutador([]); establecerPerfilServidor(null); establecerVacantesReclutador([]);
  }, []);
  // Si el backend responde 401 (token vencido), se regresa al inicio de sesión.
  useEffect(() => registrarAlVencerSesion(() => { salir(); notificar('Tu sesión terminó. Vuelve a iniciar sesión.'); }), [salir, notificar]);

  /** Vacantes publicadas y catálogo de habilidades: públicos, se piden aunque no haya sesión. */
  const recargarVacantes = useCallback(async () => {
    try {
      const promesas: [Promise<apiVacantes.HabilidadServidor[]>, Promise<Vacante[]>, Promise<Vacante[] | null>] = [
        apiVacantes.listarHabilidades(),
        apiVacantes.listarVacantes(),
        sesion?.rol === 'reclutador' ? apiVacantes.listarMisVacantes().catch(() => null) : Promise.resolve(null)
      ];
      const [catalogo, lista, mias] = await Promise.all(promesas);
      establecerHabilidades(catalogo);
      establecerVacantes(lista);
      vacantesRef.current = lista;
      if (mias) {
        establecerVacantesReclutador(mias);
        vacantesReclutadorRef.current = mias;
      }
    } catch (error) {
      notificar(mensajeDeError(error));
    }
  }, [notificar, sesion?.rol]);
  // El reclutador necesita las vacantes para pedir sus postulaciones: espera la primera carga y luego usa la lista vigente.
  const primeraCarga = useRef<Promise<unknown> | null>(null);
  const vacantesRef = useRef(vacantes);
  vacantesRef.current = vacantes;
  const vacantesReclutadorRef = useRef(vacantesReclutador);
  vacantesReclutadorRef.current = vacantesReclutador;
  useEffect(() => { primeraCarga.current = recargarVacantes(); }, [recargarVacantes]);

  /** HU-02.01: el candidato ve su perfil real (nombre, ubicación y habilidades con nivel). */
  const recargarPerfil = useCallback(async () => {
    if (sesion?.rol !== 'candidato') { establecerPerfilServidor(null); return; }
    try { establecerPerfilServidor(await apiPerfil.obtenerMiPerfil()); }
    catch (error) { notificar(mensajeDeError(error)); }
  }, [sesion, notificar]);
  useEffect(() => { void recargarPerfil(); }, [recargarPerfil]);

  /** HU-01.02: el reclutador sabe si su empresa ya fue verificada (si no, no puede publicar). */
  useEffect(() => {
    if (sesion?.rol !== 'reclutador') { establecerEmpresaReclutador(null); return; }
    let vigente = true;
    apiEmpresas.miEmpresa().then(e => { if (vigente) establecerEmpresaReclutador(e); }).catch(() => { /* Sin datos: se usa el nombre de las vacantes. */ });
    return () => { vigente = false; };
  }, [sesion]);

  /** Nombre y ubicación de cada candidato para el reclutador; no cachea fallos transitorios. */
  const perfilesCandidatos = useRef(new Map<string, Promise<apiPerfil.PerfilServidor | null>>());
  const completarCandidatos = useCallback(async (lista: Postulacion[]) => {
    const cache = perfilesCandidatos.current;
    for (const id of new Set(lista.map(p => p.idCandidato))) {
      if (!cache.has(id)) {
        cache.set(id, apiPerfil.obtenerPerfilCandidato(id).catch(() => { cache.delete(id); return null; }));
      }
    }
    return Promise.all(lista.map(async p => {
      const datos = await cache.get(p.idCandidato);
      if (!datos) return p;
      const pantalla = apiPerfil.aPantalla(datos, apiVacantes.nombreDeHabilidad);
      const declaradas = p.habilidadesDeclaradas?.length
        ? p.habilidadesDeclaradas
        : pantalla.habilidades?.map(h => `${h.nombre} · ${h.nivel}`);
      return {
        ...p,
        nombreCandidato: apiPerfil.nombreCompleto(datos),
        ubicacionCandidato: datos.ubicacion ?? '',
        tieneCv: !!datos.tieneCv,
        salarioEsperado: datos.salarioEsperado,
        habilidadesDeclaradas: declaradas
      };
    }));
  }, []);

  /** Trae del servidor las postulaciones de la persona o de las vacantes de su empresa. */
  const nombrePerfil = perfil.nombre;
  const recargar = useCallback(async () => {
    if (!sesion) return;
    establecerCargando(true);
    try {
      if (sesion.rol === 'administrador') {
        // El administrador modera el catálogo; no tiene postulaciones.
        establecerPostulaciones([]);
      } else if (sesion.rol === 'candidato') {
        establecerPostulaciones(await apiPostulaciones.listarMias(sesion.idUsuario, nombrePerfil));
      } else {
        // El reclutador ve las postulaciones de todas las vacantes de su empresa (incluidas cerradas o recién publicadas).
        await primeraCarga.current;
        const mias = await apiVacantes.listarMisVacantes().catch(() => null);
        if (mias) {
          establecerVacantesReclutador(mias);
          vacantesReclutadorRef.current = mias;
        }
        const propias = mias ?? (vacantesReclutadorRef.current.length > 0
          ? vacantesReclutadorRef.current
          : vacantesRef.current.filter(v => v.idEmpresa === sesion.idEmpresa));
        const listas = await Promise.all(propias.map(v => apiPostulaciones.listarCandidatos(v.identificador).catch(() => [])));
        establecerPostulaciones(await completarCandidatos(listas.flat()));
      }
    } catch (error) {
      notificar(mensajeDeError(error));
    } finally {
      establecerCargando(false);
    }
  }, [sesion, nombrePerfil, notificar, completarCandidatos]);
  useEffect(() => { void recargar(); }, [recargar]);

  /** NT-041: la bandeja del reclutador vive en Notificaciones; aquí solo se muestra. */
  const recargarBandeja = useCallback(async () => {
    if (sesion?.rol !== 'reclutador') return;
    try {
      const delServidor = await apiNotificaciones.listarAvisos();
      // Conserva los avisos que llegaron por SignalR y que Notificaciones aún no termina de guardar.
      establecerNotificacionesReclutador(anteriores => [
        ...anteriores.filter(n => n.identificador.startsWith('nuevo-') && !delServidor.some(s => s.idPostulacion === n.idPostulacion)),
        ...delServidor
      ]);
    } catch (error) {
      notificar(mensajeDeError(error));
    }
  }, [sesion, notificar]);
  useEffect(() => { void recargarBandeja(); }, [recargarBandeja]);

  // Tiempo real: los avisos llegan por SignalR y se vuelve a pedir la lista para mostrar el estado exacto.
  const recargarRef = useRef(recargar);
  recargarRef.current = recargar;
  const recargarBandejaRef = useRef(recargarBandeja);
  recargarBandejaRef.current = recargarBandeja;
  useEffect(() => {
    if (!sesion || sesion.rol === 'administrador') return;
    // SignalR se descarga solo con sesión iniciada; la pantalla de acceso no lo necesita.
    let desconectar: (() => void) | null = null;
    let cancelado = false;
    void import('../api/tiempoReal').then(({ conectarTiempoReal }) => { if (cancelado) return; desconectar = conectarTiempoReal(sesion.token, {
      alCambiarEstatus: aviso => {
        void recargarRef.current();
        if (sesion.rol === 'candidato') {
          notificar(`${aviso.tituloVacante}: ahora estás en «${apiPostulaciones.estadoEnPantalla(aviso.estadoNuevo)}»`);
          window.dispatchEvent(new Event('nextalent:estatus-cambiado'));
        }
      },
      alCrearPostulacion: aviso => {
        void recargarRef.current();
        // Se muestra al instante y luego se reemplaza por el aviso guardado en Notificaciones.
        establecerNotificacionesReclutador(anteriores => anteriores.some(n => n.idPostulacion === aviso.postulacionId) ? anteriores : [{
          identificador: `nuevo-${aviso.postulacionId}`, idPostulacion: aviso.postulacionId, candidato: 'Nueva postulación',
          tituloVacante: aviso.tituloVacante, empresa: empresaActual, folio: aviso.folio, fechaCreacion: aviso.creadaEn, leida: false
        }, ...anteriores]);
        notificar(`Nueva postulación · ${aviso.folio} · ${aviso.tituloVacante}`);
        window.setTimeout(() => void recargarBandejaRef.current(), 1200);
        window.setTimeout(() => void recargarBandejaRef.current(), 3500);
      },
      alReconectar: () => { void recargarRef.current(); void recargarBandejaRef.current(); }
    }); });
    const alEnfocar = () => {
      if (document.visibilityState === 'visible') {
        void recargarRef.current();
        void recargarBandejaRef.current();
      }
    };
    document.addEventListener('visibilitychange', alEnfocar);
    return () => { cancelado = true; document.removeEventListener('visibilitychange', alEnfocar); desconectar?.(); };
  }, [sesion, notificar, empresaActual]);

  /** HU-05.01: postula en el servidor y devuelve el folio. Los documentos todavía no se suben. */
  const postular = useCallback(async (idVacante: string, alCerrada?: () => void): Promise<string | null> => {
    if (!sesion) { notificar('Inicia sesión para postularte'); return null; }
    try {
      const folio = await apiPostulaciones.postular(idVacante);
      notificar(`Postulación enviada · ${folio}`);
      void recargar();
      return folio;
    } catch (error) {
      notificar(mensajeDeError(error));
      // 409 «La vacante ya esta cerrada.»: se quita de la lista y se muestran similares.
      if (error instanceof ErrorApi && error.estado === 409 && /cerrada/i.test(error.message)) {
        void recargarVacantes();
        alCerrada?.();
      }
      return null;
    }
  }, [sesion, notificar, recargar, recargarVacantes]);

  /** HU-06.02 y HU-06.03: mueve una o varias postulaciones; cada una se valida en el servidor. */
  const moverPostulaciones = useCallback(async (identificadores: string[], estado: EstadoPostulacion, motivo?: string, mensajeCandidato?: string) => {
    const resultados = await Promise.allSettled(identificadores.map(id => apiPostulaciones.moverEtapa(id, estado, motivo, mensajeCandidato)));
    const fallidas = resultados.filter((r): r is PromiseRejectedResult => r.status === 'rejected');
    const correctas = resultados.length - fallidas.length;
    if (fallidas.length === 0) notificar(`${correctas} postulación${correctas !== 1 ? 'es' : ''} movida${correctas !== 1 ? 's' : ''} a «${estado}»`);
    else notificar(`${correctas} de ${resultados.length} movidas. ${mensajeDeError(fallidas[0].reason)}`);
    await recargar();
  }, [notificar, recargar]);

  /** HU-06.01: al abrir el perfil, una postulación "Enviada" pasa a "Vista". */
  const abrirPerfilCandidato = useCallback(async (idPostulacion: string) => {
    if (postulaciones.find(p => p.identificador === idPostulacion)?.estado !== 'Enviada') return;
    try { await apiPostulaciones.abrirPerfil(idPostulacion); await recargar(); } catch (error) { notificar(mensajeDeError(error)); }
  }, [postulaciones, recargar, notificar]);

  /** HU-03.01: publica en Vacantes; Postulaciones recibe VacantePublicada y ya acepta postulaciones. */
  const publicar = useCallback(async (datos: NuevaVacante): Promise<boolean> => {
    if (datos.salarioMinimo <= 0 || datos.salarioMaximo < datos.salarioMinimo || !datos.titulo.trim()) { notificar('Revisa el título y el rango salarial'); return false; }
    try {
      const creada = await apiVacantes.publicarVacante(datos, new Map(habilidades.map(h => [h.nombre, h.id])));
      establecerVacantes(anteriores => [creada, ...anteriores.filter(v => v.identificador !== creada.identificador)]);
      establecerVacantesReclutador(anteriores => [creada, ...anteriores.filter(v => v.identificador !== creada.identificador)]);
      notificar(`Vacante publicada · ${creada.titulo}`);
      return true;
    } catch (error) {
      // publicarVacante lanza Error simple si una habilidad no está en el catálogo.
      notificar(error instanceof Error && !(error instanceof ErrorApi) ? error.message : mensajeDeError(error));
      return false;
    }
  }, [notificar, habilidades]);

  /** Preferencias que Identidad aún no guarda (por ejemplo, WhatsApp). Nunca CURP, domicilio, foto ni celular. */
  const actualizarPerfil = useCallback((siguiente: Partial<PerfilUsuario>) => {
    if (!idCandidatoActual) return;
    const { curp: _curp, calle: _calle, numeroExterior: _numero, colonia: _colonia, codigoPostal: _cp, datosFotografia: _foto, celular: _celular, ...seguro } = siguiente;
    establecerPerfilesLocales(anteriores => ({ ...anteriores, [idCandidatoActual]: { ...anteriores[idCandidatoActual], ...seguro } }));
  }, [idCandidatoActual]);
  /** Datos personales, CURP, domicilio y habilidades se guardan en Identidad; la foto, en el navegador. */
  const guardarPerfil = useCallback(async (siguiente: Partial<PerfilUsuario>): Promise<boolean> => {
    if (!perfilServidor) {
      actualizarPerfil(siguiente);
      notificar('Cambios de perfil guardados en este navegador');
      return true;
    }
    try {
      const datos = await apiPerfil.guardarMiPerfil(perfilServidor, siguiente, new Map(habilidades.map(h => [h.nombre, h.id])));
      establecerPerfilServidor(datos);
      actualizarPerfil(siguiente);
      notificar('Perfil guardado');
      return true;
    } catch (error) {
      notificar(mensajeDeError(error));
      return false;
    }
  }, [actualizarPerfil, notificar, perfilServidor, habilidades]);

  const preferenciasReclutador: PreferenciasReclutador = useMemo(() => ({
    nombreContacto: empresaReclutador?.nombreContacto || (sesion ? nombreDesdeCorreo(sesion.correo) : ''),
    empresa: empresaReclutador?.nombre ?? empresaActual,
    correo: sesion?.correo ?? '',
    celular: '',
    aceptaWhatsapp: false,
    sitioWeb: empresaReclutador?.sitioWeb ?? '',
    ...(idCandidatoActual ? (reclutadoresLocales[idCandidatoActual] ?? {}) : {}),
    ...(empresaReclutador ? {
      nombreContacto: empresaReclutador.nombreContacto || (sesion ? nombreDesdeCorreo(sesion.correo) : ''),
      empresa: empresaReclutador.nombre,
      sitioWeb: empresaReclutador.sitioWeb ?? ''
    } : {}),
    datosFotografia: fotoPerfil
  }), [sesion, idCandidatoActual, empresaActual, empresaReclutador, reclutadoresLocales, fotoPerfil]);

  const actualizarPreferenciasReclutador = useCallback(async (siguiente: Partial<PreferenciasReclutador>): Promise<boolean> => {
    if (idCandidatoActual) {
      const { datosFotografia: _foto, ...local } = siguiente;
      establecerReclutadoresLocales(anteriores => ({
        ...anteriores,
        [idCandidatoActual]: { ...anteriores[idCandidatoActual], ...local }
      }));
    }
    const tocaEmpresa = 'nombreContacto' in siguiente || 'empresa' in siguiente || 'sitioWeb' in siguiente;
    if (!tocaEmpresa || sesion?.rol !== 'reclutador') {
      return true;
    }
    try {
      const actualizada = await apiEmpresas.actualizarMiEmpresa({
        nombreContacto: siguiente.nombreContacto ?? preferenciasReclutador.nombreContacto,
        nombreEmpresa: siguiente.empresa ?? preferenciasReclutador.empresa,
        sitioWeb: siguiente.sitioWeb?.trim() || null
      });
      establecerEmpresaReclutador(actualizada);
      const sincronizar = (lista: Vacante[]) => lista.map(v => v.idEmpresa === actualizada.empresaId
        ? { ...v, empresa: actualizada.nombre, sitioWeb: actualizada.sitioWeb ?? undefined }
        : v);
      establecerVacantes(sincronizar);
      establecerVacantesReclutador(sincronizar);
      notificar('Perfil guardado');
      return true;
    } catch (error) {
      notificar(mensajeDeError(error));
      return false;
    }
  }, [idCandidatoActual, sesion?.rol, preferenciasReclutador, notificar]);

  /** Marca todos los avisos; el cambio se ve de inmediato y se confirma en el servidor. */
  const marcarNotificacionesLeidas = useCallback(() => {
    establecerNotificacionesReclutador(lista => lista.map(n => ({ ...n, leida: true })));
    apiNotificaciones.marcarTodasLeidas().catch(error => notificar(mensajeDeError(error)));
  }, [notificar]);
  /** Marca un solo aviso como leído (NT-041). */
  const marcarNotificacionLeida = useCallback((identificador: string) => {
    establecerNotificacionesReclutador(lista => lista.map(n => n.identificador === identificador ? { ...n, leida: true } : n));
    if (!identificador.startsWith('nuevo-')) apiNotificaciones.marcarLeida(identificador).catch(error => notificar(mensajeDeError(error)));
  }, [notificar]);

  const valor = useMemo<EstadoAplicacion>(() => ({
    sesion, entrar, salir, vacantes, vacantesReclutador, catalogoHabilidades, categoriasHabilidades, recargarCatalogo: recargarVacantes, recargarPerfil, postulaciones, cargandoPostulaciones, perfil, idCandidatoActual, idEmpresaActual, empresaReclutador,
    postular, publicar, moverPostulaciones, abrirPerfilCandidato, actualizarPerfil, guardarPerfil,
    preferenciasReclutador, actualizarPreferenciasReclutador, notificacionesReclutador, marcarNotificacionesLeidas, marcarNotificacionLeida, avisoTemporal, notificar, cambiarFoto
  }), [sesion, entrar, salir, vacantes, vacantesReclutador, catalogoHabilidades, categoriasHabilidades, recargarVacantes, recargarPerfil, postulaciones, cargandoPostulaciones, perfil, idCandidatoActual, idEmpresaActual, empresaReclutador,
    postular, publicar, moverPostulaciones, abrirPerfilCandidato, actualizarPerfil, guardarPerfil,
    preferenciasReclutador, actualizarPreferenciasReclutador, notificacionesReclutador, marcarNotificacionesLeidas, marcarNotificacionLeida, avisoTemporal, notificar, cambiarFoto]);
  return <ContextoAplicacion.Provider value={valor}>{children}</ContextoAplicacion.Provider>;
}
/** Permite que un componente consulte los datos globales. */
export const usarAplicacion = () => { const ctx = useContext(ContextoAplicacion); if (!ctx) throw Error('Falta ProveedorAplicacion'); return ctx; };
