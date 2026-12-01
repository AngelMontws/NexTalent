using NexTalent.Contracts;
using NexTalent.Notificaciones.Infrastructure.Mensajeria;

namespace NexTalent.Notificaciones.Application.Tests;

/// <summary>HU-01.01 c3: correo con el enlace de verificación (24 h).</summary>
public sealed class VerificacionCorreoTests
{
    private static readonly VerificacionCorreoSolicitada Evento = new(
        Guid.NewGuid(), new DateTimeOffset(2026, 11, 29, 20, 0, 0, TimeSpan.Zero), Guid.NewGuid(),
        "nuevo@ejemplo.com", "abc-_123", new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("http://localhost:5173", "http://localhost:5173/verificar-correo?token=abc-_123")]
    [InlineData("https://nextalent.mx/", "https://nextalent.mx/verificar-correo?token=abc-_123")]
    [InlineData(null, "http://localhost:5173/verificar-correo?token=abc-_123")]
    public void Enlace_ApuntaALaPantallaDeVerificacion(string? urlBase, string esperado) =>
        Assert.Equal(esperado, VerificacionCorreoConsumidor.Enlace(urlBase, Evento.Token));

    [Fact]
    public void Enlace_EscapaCaracteresEspeciales() =>
        Assert.EndsWith("token=a%2Bb%3D", VerificacionCorreoConsumidor.Enlace("http://x", "a+b="));

    [Fact]
    public void Cuerpo_IncluyeEnlaceYVencimientoEnHoraDeMexico()
    {
        var cuerpo = VerificacionCorreoConsumidor.Cuerpo(Evento, "http://x/verificar-correo?token=t");

        Assert.Contains("http://x/verificar-correo?token=t", cuerpo);
        Assert.Contains("vence el 30/11/2026 a las 14:00", cuerpo);
    }

    [Fact]
    public void CorreoVerificado_IncluyeEnlaceYConfirmacion()
    {
        var cuerpo = CorreoVerificadoConsumidor.Cuerpo("https://nextalent.mx");

        Assert.Contains("verificada", cuerpo);
        Assert.Contains("postularte", cuerpo);
        Assert.Contains("https://nextalent.mx", cuerpo);
    }
}

/// <summary>HU-08.03: aviso al reclutador cuando el administrador modera su vacante.</summary>
public sealed class VacanteModeradaTextoTests
{
    private static VacanteModerada Evento(string accion) => new(
        Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Analista de Datos Jr.", accion, "Pide un pago por adelantado.");

    [Fact]
    public void Rechazada_AvisaQueSeCerroConElMotivo()
    {
        Assert.Equal("NexTalent | Cerramos tu vacante «Analista de Datos Jr.»", VacanteModeradaConsumidor.Asunto(Evento("Rechazada")));
        Assert.Contains("Motivo: Pide un pago por adelantado.", VacanteModeradaConsumidor.Cuerpo(Evento("Rechazada")));
    }

    [Fact]
    public void Aprobada_AvisaQueVuelveAEstarPublicada() =>
        Assert.Contains("vuelve a estar publicada", VacanteModeradaConsumidor.Asunto(Evento("Aprobada")));
}
