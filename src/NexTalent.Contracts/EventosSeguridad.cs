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