namespace NexTalent.Contracts;

/// <summary>
/// Identidad la publica al 5.º intento fallido consecutivo de login (HU-01.03, RN-01).
/// Contiene el correo del usuario: solo la consume Notificaciones y no se registra en logs.
/// </summary>
public sealed record CuentaBloqueada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid UsuarioId,
    string Email,
    DateTimeOffset BloqueadoHasta);

/// <summary>
/// Identidad la publica al registrar un usuario o solicitar un nuevo enlace de verificacion (HU-01.01 c3).
/// Contiene correo y token en claro: solo la consume Notificaciones y no se registra en logs.
/// </summary>
public sealed record VerificacionCorreoSolicitada(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid UsuarioId,
    string Email,
    string Token,
    DateTimeOffset ExpiraEn);

/// <summary>
/// Identidad la publica cuando el usuario confirma su correo electronico.
/// Postulaciones la usa para habilitar postulaciones y Notificaciones para enviar el correo de confirmacion.
/// </summary>
public sealed record CorreoVerificado(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    Guid UsuarioId,
    string Email);