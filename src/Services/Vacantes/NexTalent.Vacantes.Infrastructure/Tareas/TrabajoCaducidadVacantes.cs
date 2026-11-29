using Hangfire;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexTalent.Contracts;
using NexTalent.Vacantes.Domain;
using NexTalent.Vacantes.Infrastructure.Persistence;

namespace NexTalent.Vacantes.Infrastructure.Tareas;

/// <summary>
/// HU-03.03 y RN-04: tarea diaria en Hangfire (cola "vacantes").
/// - Dia 27 (3 dias antes de expirar): publica VacantePorVencer y marca recordatorio_27d_enviado = 1.
/// - Dia 30 (expira_en &lt;= ahora): cierra la vacante y publica VacanteCerrada (Causa = Caducidad).
/// </summary>
[Queue("vacantes")]
public sealed class TrabajoCaducidadVacantes(
    VacantesDbContext db,
    TimeProvider reloj,
    ILogger<TrabajoCaducidadVacantes> log,
    IPublishEndpoint? bus = null)
{
    private const int LoteMaximo = 500;

    public async Task EjecutarAsync(CancellationToken ct = default)
    {
        var ahora = reloj.GetUtcNow();
        ahora = new DateTimeOffset(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
        var ahoraUtc = ahora.UtcDateTime;
        var limiteAviso = ahoraUtc.AddDays(ReglasVigenciaVacante.DiasAvisoPrevio);

        var porAvisar = await db.Vacantes
            .Where(v => v.Estado == "Publicada"
                && !v.Recordatorio27dEnviado
                && v.ExpiraEn != null
                && v.ExpiraEn > ahoraUtc
                && v.ExpiraEn <= limiteAviso)
            .OrderBy(v => v.ExpiraEn)
            .Take(LoteMaximo)
            .ToListAsync(ct);

        foreach (var v in porAvisar)
        {
            if (!ReglasVigenciaVacante.DebeEnviarRecordatorio(v.Estado, v.Recordatorio27dEnviado, v.ExpiraEn, ahoraUtc))
            {
                continue;
            }

            v.Recordatorio27dEnviado = true;

            if (bus is not null)
            {
                var expiraDto = new DateTimeOffset(DateTime.SpecifyKind(v.ExpiraEn!.Value, DateTimeKind.Utc));
                await bus.Publish(new VacantePorVencer(
                    Guid.CreateVersion7(),
                    ahora,
                    v.Id,
                    v.EmpresaId,
                    v.ReclutadorId,
                    v.Titulo,
                    expiraDto), ct);
            }
        }

        var porCaducar = await db.Vacantes
            .Where(v => v.Estado == "Publicada"
                && v.ExpiraEn != null
                && v.ExpiraEn <= ahoraUtc)
            .OrderBy(v => v.ExpiraEn)
            .Take(LoteMaximo)
            .ToListAsync(ct);

        foreach (var v in porCaducar)
        {
            if (!ReglasVigenciaVacante.DebeCaducar(v.Estado, v.ExpiraEn, ahoraUtc))
            {
                continue;
            }

            v.Estado = "Cerrada";
            v.VersionEvento++;

            if (bus is not null)
            {
                await bus.Publish(new VacanteCerrada(
                    Guid.CreateVersion7(),
                    ahora,
                    v.Id,
                    v.EmpresaId,
                    v.Titulo,
                    CausasCierre.Caducidad,
                    ahora,
                    v.VersionEvento), ct);
            }
        }

        if (porAvisar.Count > 0 || porCaducar.Count > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        log.LogInformation(
            "TrabajoCaducidadVacantes ejecutado: {Avisos} avisos de vencimiento, {Caducadas} vacantes cerradas por caducidad.",
            porAvisar.Count,
            porCaducar.Count);
    }
}