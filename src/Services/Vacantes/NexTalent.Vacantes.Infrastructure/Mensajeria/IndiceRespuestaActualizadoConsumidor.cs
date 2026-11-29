using MassTransit;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Vacantes.Infrastructure.Persistence;

namespace NexTalent.Vacantes.Infrastructure.Mensajeria;

/// <summary>
/// HU-05.03 c3 / HU-04.03 c2: guarda en vacantes.empresa_resumen el índice de respuesta que calcula Postulaciones,
/// para mostrarlo en la tarjeta y el detalle de cada vacante. Cada evento trae el cálculo completo (no un incremento):
/// si un mensaje llega tarde, el siguiente cambio de esa empresa lo corrige. Sin columna nueva: no cambia el esquema.
/// </summary>
public sealed class IndiceRespuestaActualizadoConsumidor(VacantesDbContext db) : IConsumer<IndiceRespuestaActualizado>
{
    public async Task Consume(ConsumeContext<IndiceRespuestaActualizado> contexto)
    {
        var e = contexto.Message;
        var resumen = await db.Empresas.FirstOrDefaultAsync(x => x.EmpresaId == e.EmpresaId, contexto.CancellationToken);
        if (resumen is null)
        {
            // La empresa aún no está en Vacantes (no verificada): no hay tarjeta donde mostrarlo.
            return;
        }

        resumen.IndiceRespuestaPct = Math.Clamp(e.IndiceRespuestaPct, 0m, 100m);
        resumen.ActualizadoEn = e.OcurridoEn.UtcDateTime;
        await db.SaveChangesAsync(contexto.CancellationToken);
    }
}
