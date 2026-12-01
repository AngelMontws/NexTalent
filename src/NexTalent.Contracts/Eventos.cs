namespace NexTalent.Contracts;

// Contratos de docs/backend2/contratos-eventos.md. Reglas:
// - EventoId sirve para descartar repetidos. Fechas en UTC.
// - Version crece en cada cambio de la misma entidad; se ignora una version anterior.
// - Estados, causas y niveles viajan como texto (ver Valores.cs).
// - Nunca viajan CURP, CV, direccion, datos bancarios ni contrasenas.

/// <summary>Identidad aprueba o rechaza una empresa. Motivo solo lo usa Notificaciones para el correo.</summary>
public sealed record EmpresaVerificada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid EmpresaId,
    string Nombre,
    bool Verificada,
    long Version,
    string? Motivo = null);

/// <summary>Identidad actualiza datos publicos de una empresa (razon social o sitio web).</summary>
public sealed record EmpresaActualizada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid EmpresaId,
    string Nombre,
    string? SitioWeb,
    bool Verificada);

/// <summary>Nivel: ver <see cref="Niveles"/>.</summary>
public sealed record HabilidadDePerfil(Guid HabilidadId, string Nivel);

/// <summary>Identidad publica el perfil completo. Las banderas evitan copiar datos personales.</summary>
public sealed record PerfilHabilidadesActualizado(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid CandidatoId,
    IReadOnlyList<HabilidadDePerfil> Habilidades,
    bool TieneNombre,
    bool TieneContacto,
    long Version,
    bool EmailVerificado = true);

/// <summary>
/// Identidad publica el contacto de un usuario. Contiene datos personales:
/// solo lo consume Notificaciones y no se registra en logs.
/// </summary>
public sealed record ContactoActualizado(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid UsuarioId,
    string Rol,
    Guid? EmpresaId,
    string Email,
    string? TelefonoWhatsapp,
    bool WhatsappOptIn,
    DateTimeOffset? WhatsappOptInFecha,
    long Version);

/// <summary>
/// Notificaciones confirma o revoca el consentimiento de WhatsApp (codigo OTP o palabra BAJA).
/// Identidad actualiza usuario.whatsapp_opt_in al consumirlo.
/// </summary>
public sealed record ConsentimientoWhatsappCambiado(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid UsuarioId,
    string Rol,
    Guid? EmpresaId,
    string? TelefonoWhatsapp,
    bool OptIn,
    DateTimeOffset? OptInFecha,
    long Version);

/// <summary>Nivel: ver <see cref="Niveles"/>.</summary>
public sealed record HabilidadDeVacante(Guid HabilidadId, string Nivel, bool EsRequerida);

/// <summary>Vacantes la publica al publicar, editar, renovar o reabrir.</summary>
public sealed record VacantePublicada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid VacanteId,
    Guid EmpresaId,
    string NombreEmpresa,
    string Titulo,
    Guid? ReclutadorId,
    decimal SalarioMin,
    decimal SalarioMax,
    string TipoSalario,
    DateTimeOffset PublicadaEn,
    DateTimeOffset ExpiraEn,
    IReadOnlyList<HabilidadDeVacante> Habilidades,
    long Version);

/// <summary>Cierre definitivo. Causa: ver <see cref="CausasCierre"/>. Comparte Version con VacantePublicada.</summary>
public sealed record VacanteCerrada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid VacanteId,
    Guid EmpresaId,
    string Titulo,
    string Causa,
    DateTimeOffset CerradaEn,
    long Version);

/// <summary>Postulaciones crea una postulacion (T01).</summary>
public sealed record PostulacionCreada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid PostulacionId,
    string Folio,
    Guid CandidatoId,
    Guid VacanteId,
    Guid EmpresaId,
    string TituloVacante,
    string NombreEmpresa,
    DateTimeOffset CreadaEn);

/// <summary>
/// Cambio de etapa (T02 a T06). Estados: ver <see cref="Estados"/>. Causa: ver <see cref="CausasCambio"/>.
/// El motivo no viaja porque puede contener texto personal. MensajeCandidato (opcional, HU-06.03) es el texto
/// que el reclutador escribió para el candidato; Notificaciones lo agrega al correo, no a la plantilla de WhatsApp.
/// </summary>
public sealed record EstatusCambiado(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid PostulacionId,
    string Folio,
    Guid CandidatoId,
    Guid VacanteId,
    Guid EmpresaId,
    string TituloVacante,
    string NombreEmpresa,
    string EstadoAnterior,
    string EstadoNuevo,
    string Causa,
    DateTimeOffset CambiadoEn,
    int Secuencia,
    string? MensajeCandidato = null);

/// <summary>
/// HU-05.03 c3: Postulaciones recalcula el índice de respuesta de una empresa cada vez que se crea o cambia una
/// postulación suya. Vacantes lo guarda en empresa_resumen para mostrarlo en las tarjetas y el detalle.
/// Respondidas: salieron de «Enviada», sin contar los cierres automáticos por VacanteCerrada.
/// </summary>
public sealed record IndiceRespuestaActualizado(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid EmpresaId,
    decimal IndiceRespuestaPct,
    int TotalPostulaciones,
    int PostulacionesRespondidas);
    /// <summary>Vacantes la publica a los 27 dias de vigencia (3 dias antes de caducar) para avisar al reclutador.</summary>
public sealed record VacantePorVencer(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid VacanteId,
    Guid EmpresaId,
    Guid ReclutadorId,
    string Titulo,
    DateTimeOffset ExpiraEn);
/// <summary>
/// Vacantes la publica cuando un administrador aprueba o rechaza una vacante reportada (HU-08.03).
/// Incluye ReclutadorId y Motivo para que Notificaciones envie el aviso por correo al reclutador.
/// </summary>
public sealed record VacanteModerada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid VacanteId,
    Guid EmpresaId,
    Guid ReclutadorId,
    string Titulo,
    string Accion,
    string Motivo);
