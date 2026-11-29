using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexTalent.Contracts;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Domain;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Infrastructure.Mensajeria;

/// <summary>
/// HU-01.01 c3: Identidad publica VerificacionCorreoSolicitada al registrar (o reenviar) y aquí se manda el correo
/// con el enlace {Frontend:BaseUrl}/verificar-correo?token=... (vigencia de 24 h).
/// El token NO se guarda en notificaciones: solo viaja en el correo. Idempotente por EventoId.
/// </summary>
public sealed class VerificacionCorreoConsumidor(
    NotificacionesDbContext db, ICorreo correo, TimeProvider reloj, IConfiguration configuracion)
    : IConsumer<VerificacionCorreoSolicitada>
{
    public const string Plantilla = "HU-01.01:VerificacionCorreo";
    private const string UrlPorDefecto = "http://localhost:5173";

    /// <summary>México usa UTC-6 fijo (sin horario de verano).</summary>
    private static readonly TimeSpan HoraMexico = TimeSpan.FromHours(-6);

    public Task Consume(ConsumeContext<VerificacionCorreoSolicitada> contexto) =>
        ProcesarAsync(contexto.Message, contexto.CancellationToken);

    /// <summary>Separado de Consume para poder probarlo sin MassTransit.</summary>
    public async Task ProcesarAsync(VerificacionCorreoSolicitada e, CancellationToken ct)
    {
        if (await db.Notificaciones.AnyAsync(
                x => x.EventoId == e.EventoId && x.UsuarioId == e.UsuarioId && x.Canal == Canal.Email, ct))
        {
            return;
        }

        var ahora = reloj.GetUtcNow();
        var envio = await correo.EnviarAsync(e.Email, Asunto, Cuerpo(e, Enlace(configuracion["Frontend:BaseUrl"], e.Token)), ct);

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

    public const string Asunto = "NexTalent | Confirma tu correo";

    public static string Enlace(string? urlBase, string token) =>
        $"{(string.IsNullOrWhiteSpace(urlBase) ? UrlPorDefecto : urlBase.TrimEnd('/'))}/verificar-correo?token={Uri.EscapeDataString(token)}";

    public static string Cuerpo(VerificacionCorreoSolicitada e, string enlace) =>
        "NexTalent | Confirma tu correo\n"
        + "Gracias por registrarte. Para confirmar que este correo es tuyo, abre el enlace:\n"
        + $"{enlace}\n"
        + $"El enlace vence el {e.ExpiraEn.ToOffset(HoraMexico):dd/MM/yyyy 'a las' HH:mm} (24 horas).\n"
        + "Si tú no creaste la cuenta, ignora este mensaje.";
}
