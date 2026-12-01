using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexTalent.Contracts;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Domain;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Infrastructure.Mensajeria;

/// <summary>
/// Identidad publica CorreoVerificado al confirmar el enlace de verificacion.
/// Aqui se envia un correo de bienvenida/confirmacion al usuario. Idempotente por EventoId.
/// </summary>
public sealed class CorreoVerificadoConsumidor(
    NotificacionesDbContext db, ICorreo correo, TimeProvider reloj, IConfiguration configuracion)
    : IConsumer<CorreoVerificado>
{
    public const string Plantilla = "HU-01.01:CorreoVerificado";
    public const string Asunto = "NexTalent | Tu correo fue verificado";
    private const string UrlPorDefecto = "http://localhost:5173";

    public Task Consume(ConsumeContext<CorreoVerificado> contexto) =>
        ProcesarAsync(contexto.Message, contexto.CancellationToken);

    /// <summary>Separado de Consume para poder probarlo sin MassTransit.</summary>
    public async Task ProcesarAsync(CorreoVerificado e, CancellationToken ct)
    {
        if (await db.Notificaciones.AnyAsync(
                x => x.EventoId == e.EventoId && x.UsuarioId == e.UsuarioId && x.Canal == Canal.Email, ct))
        {
            return;
        }

        var ahora = reloj.GetUtcNow();
        var url = string.IsNullOrWhiteSpace(configuracion["Frontend:BaseUrl"])
            ? UrlPorDefecto
            : configuracion["Frontend:BaseUrl"]!.TrimEnd('/');
        var envio = await correo.EnviarAsync(e.Email, Asunto, Cuerpo(url), ct);

        db.Notificaciones.Add(new NotificacionFila
        {
            Id = Guid.CreateVersion7(),
            EventoId = e.EventoId,
            UsuarioId = e.UsuarioId,
            Canal = Canal.Email,
            Plantilla = Plantilla,
            EstadoEnvio = envio.Exito ? EstadoEnvio.Enviada : EstadoEnvio.Fallida,
            Intentos = 1,
            CreadaEn = ahora,
            EnviadaEn = envio.Exito ? ahora : null,
            IdExterno = envio.IdExterno,
            UltimoError = envio.CodigoError
        });

        await db.SaveChangesAsync(ct);
    }

    public static string Cuerpo(string urlBase) =>
        "NexTalent | ¡Tu correo fue verificado!\n"
        + "Tu cuenta ya está verificada y lista para usar.\n"
        + "Ya puedes postularte a las vacantes disponibles en NexTalent.\n"
        + $"Entra aquí: {urlBase}";
}
