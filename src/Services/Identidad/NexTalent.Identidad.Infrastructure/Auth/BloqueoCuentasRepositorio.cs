using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexTalent.Contracts;
using NexTalent.Identidad.Application.Auth;
using NexTalent.Identidad.Infrastructure.Persistence;

namespace NexTalent.Identidad.Infrastructure.Auth;

/// <summary>
/// HU-01.03 / RN-01. El incremento es un UPDATE atomico en SQL Server (sin leer-modificar-escribir).
/// El aviso se publica por la Outbox de MassTransit: Notificaciones envia el correo. Sin RabbitMQ
/// configurado, el bloqueo se aplica igual y solo se registra una advertencia.
/// </summary>
public sealed class BloqueoCuentasRepositorio(
    IdentidadDbContext db,
    TimeProvider reloj,
    ILogger<BloqueoCuentasRepositorio> log,
    IPublishEndpoint? bus = null) : IBloqueoCuentas
{
    public Task ReiniciarAsync(Guid usuarioId, CancellationToken ct) =>
        db.Usuarios.Where(u => u.Id == usuarioId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.IntentosFallidos, 0)
                .SetProperty(u => u.BloqueadoHasta, (DateTime?)null), ct);

    public async Task<bool> RegistrarFalloAsync(Guid usuarioId, string email, DateTime ahoraUtc, CancellationToken ct)
    {
        var hasta = ahoraUtc.Add(PoliticaBloqueo.Duracion);
        const int maximo = PoliticaBloqueo.MaximoIntentos;

        // En un mismo SET, SQL Server evalua ambas expresiones con los valores previos de la fila.
        await db.Usuarios.Where(u => u.Id == usuarioId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.IntentosFallidos, u => u.IntentosFallidos + 1)
                .SetProperty(u => u.BloqueadoHasta,
                    u => u.IntentosFallidos + 1 >= maximo ? hasta : u.BloqueadoHasta), ct);

        var estado = await db.Usuarios.AsNoTracking()
            .Where(u => u.Id == usuarioId)
            .Select(u => new { u.IntentosFallidos, u.BloqueadoHasta })
            .FirstOrDefaultAsync(ct);

        // Solo el fallo que cruza el umbral (el 5.º) dispara el aviso.
        if (estado is not { IntentosFallidos: maximo, BloqueadoHasta: { } bloqueadoHasta })
        {
            return false;
        }

        if (bus is null)
        {
            log.LogWarning("Cuenta {UsuarioId} bloqueada hasta {Hasta:u}; sin RabbitMQ no se envia el aviso por correo.",
                usuarioId, bloqueadoHasta);
            return true;
        }

        await bus.Publish(new CuentaBloqueada(
            Guid.CreateVersion7(),
            reloj.GetUtcNow(),
            usuarioId,
            email,
            new DateTimeOffset(DateTime.SpecifyKind(bloqueadoHasta, DateTimeKind.Utc))), ct);
        await db.SaveChangesAsync(ct); // confirma el mensaje en la Outbox (RNF-09)

        return true;
    }
}