using NexTalent.Contracts;
using NexTalent.Notificaciones.Infrastructure.Mensajeria;

namespace NexTalent.Notificaciones.Application.Tests;

/// <summary>HU-03.03: texto del aviso al reclutador cuando su vacante está por vencer.</summary>
public sealed class VacantePorVencerTextoTests
{
    private static VacantePorVencer Evento(DateTimeOffset expira) =>
        new(Guid.NewGuid(), expira.AddDays(-3), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Analista de Datos Jr.", expira);

    [Fact]
    public void Cuerpo_MuestraLaFechaEnHoraDeMexico()
    {
        // 03:00 UTC del 2 de diciembre todavía es 1 de diciembre en México (UTC-6).
        var cuerpo = VacantePorVencerConsumidor.Cuerpo(Evento(new DateTimeOffset(2026, 12, 2, 3, 0, 0, TimeSpan.Zero)));

        Assert.Contains("«Analista de Datos Jr.» vence el 01/12/2026", cuerpo);
        Assert.Contains("renuévala 30 días más", cuerpo);
    }

    [Fact]
    public void Asunto_IncluyeElTituloDeLaVacante()
    {
        Assert.Equal("NexTalent | Tu vacante «Analista de Datos Jr.» vence pronto",
            VacantePorVencerConsumidor.Asunto(Evento(DateTimeOffset.UtcNow)));
    }
}
