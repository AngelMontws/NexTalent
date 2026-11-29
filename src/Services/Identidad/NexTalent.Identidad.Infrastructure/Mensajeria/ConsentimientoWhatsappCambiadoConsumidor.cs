using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexTalent.Contracts;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Infrastructure.Persistence;

namespace NexTalent.Identidad.Infrastructure.Mensajeria;

/// <summary>
/// Sincroniza telefono_whatsapp, whatsapp_opt_in y whatsapp_opt_in_fecha en identidad.usuario
/// cuando Notificaciones confirma el codigo OTP o procesa la palabra clave BAJA (HU-07.01).
/// Ignora eventos con Version vieja o ya superada.
/// </summary>
public sealed class ConsentimientoWhatsappCambiadoConsumidor(
    IdentidadDbContext db,
    ILogger<ConsentimientoWhatsappCambiadoConsumidor> log)
    : IConsumer<ConsentimientoWhatsappCambiado>
{
    public async Task Consume(ConsumeContext<ConsentimientoWhatsappCambiado> contexto)
    {
        var e = contexto.Message;
        var ct = contexto.CancellationToken;

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == e.UsuarioId, ct);
        if (usuario is null)
        {
            log.LogWarning(
                "ConsentimientoWhatsappCambiado ignorado: usuario {UsuarioId} no encontrado.",
                e.UsuarioId);
            return;
        }

        var cambio = ReglasConsentimientoWhatsapp.Evaluar(
            usuario.WhatsappVersion,
            e.Version,
            e.TelefonoWhatsapp,
            e.OptIn,
            e.OptInFecha,
            e.OcurridoEn);

        if (cambio is null)
        {
            log.LogInformation(
                "ConsentimientoWhatsappCambiado ignorado por version vieja/superada para usuario {UsuarioId} (evento {VersionEvento}, actual {VersionActual}).",
                e.UsuarioId,
                e.Version,
                usuario.WhatsappVersion);
            return;
        }

        usuario.TelefonoWhatsapp = cambio.TelefonoWhatsapp;
        usuario.WhatsappOptIn = cambio.OptIn;
        usuario.WhatsappOptInFecha = cambio.OptInFechaUtc;
        usuario.WhatsappVersion = cambio.Version;

        await db.SaveChangesAsync(ct);
    }
}