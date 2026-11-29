using MassTransit;
using NexTalent.Contracts;
using NexTalent.Postulaciones.Application;
using NexTalent.Postulaciones.Domain;

namespace NexTalent.Postulaciones.Infrastructure.Mensajeria;

/// <summary>
/// HU-05.03 c3: cada postulación nueva o cambio de etapa (incluidos los cierres automáticos) recalcula
/// el índice de respuesta de la empresa y lo publica para que Vacantes lo muestre.
/// Escucha los eventos propios: como salen de la Outbox, solo se recalcula sobre cambios ya confirmados.
/// </summary>
public sealed class IndiceRespuestaConsumidor(IPostulacionRepositorio postulaciones, TimeProvider reloj)
    : IConsumer<PostulacionCreada>, IConsumer<EstatusCambiado>
{
    public Task Consume(ConsumeContext<PostulacionCreada> contexto) =>
        RecalcularAsync(contexto, contexto.Message.EmpresaId);

    public Task Consume(ConsumeContext<EstatusCambiado> contexto) =>
        RecalcularAsync(contexto, contexto.Message.EmpresaId);

    private async Task RecalcularAsync(ConsumeContext contexto, Guid empresaId)
    {
        var r = IndiceRespuesta.Calcular(await postulaciones.ListarPorEmpresaAsync(empresaId, contexto.CancellationToken));
        await contexto.Publish(new IndiceRespuestaActualizado(
            Guid.CreateVersion7(), reloj.GetUtcNow(), empresaId, r.Porcentaje, r.Total, r.Respondidas),
            contexto.CancellationToken);
    }
}
