using MassTransit;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Domain;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Infrastructure.Mensajeria;

/// <summary>
/// HU-01.03: avisa por correo que la cuenta se bloqueo 15 minutos tras 5 intentos fallidos.
/// El correo viaja en el evento (no hay contacto_replica garantizado para cuentas nuevas).
/// Se puede repetir sin duplicar: (evento_id, usuario_id, canal) es unico.
/// </summary>
public sealed class CuentaBloqueadaConsumidor(NotificacionesDbContext db, ICorreo correo, TimeProvider reloj)
    : IConsumer<CuentaBloqueada>
{
    public const string Plantilla = "HU-01.03:CuentaBloqueada";

    public async Task Consume(ConsumeContext<CuentaBloqueada> contexto)
    {
        var e = contexto.Message;
        var ct = contexto.CancellationToken;

        if (await db.Notificaciones.AnyAsync(
                x => x.EventoId == e.EventoId && x.UsuarioId == e.UsuarioId && x.Canal == Canal.Email, ct))
        {
            return;
        }

        var asunto = "NexTalent | Tu cuenta fue bloqueada temporalmente";
        var cuerpo =
            "NexTalent | Seguridad de tu cuenta\n"
            + "Detectamos 5 intentos fallidos consecutivos de inicio de sesión.\n"
            + $"Por seguridad, bloqueamos tu cuenta durante 15 minutos (hasta las {e.BloqueadoHasta.UtcDateTime:HH:mm} UTC).\n"
            + "Si no fuiste tú, cambia tu contraseña cuando recuperes el acceso.";

        var ahora = reloj.GetUtcNow();
        var envio = await correo.EnviarAsync(e.Email, asunto, cuerpo, ct);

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
}