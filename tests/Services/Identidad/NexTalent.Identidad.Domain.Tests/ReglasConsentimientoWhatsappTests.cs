using NexTalent.Identidad.Application;

namespace NexTalent.Identidad.Domain.Tests;

/// <summary>HU-07.01: sincronización de consentimiento WhatsApp e idempotencia por versión.</summary>
public class ReglasConsentimientoWhatsappTests
{
    private static readonly DateTimeOffset Ocurrido = new(2026, 11, 28, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FechaOptIn = new(2026, 11, 28, 17, 55, 0, TimeSpan.Zero);

    [Fact]
    public void VersionNueva_OptInActivo_ActualizaCamposYUsaOptInFecha()
    {
        var cambio = ReglasConsentimientoWhatsapp.Evaluar(
            versionActual: 0,
            versionEvento: 1,
            telefonoWhatsapp: " +525512345678 ",
            optIn: true,
            optInFecha: FechaOptIn,
            ocurridoEn: Ocurrido);

        Assert.NotNull(cambio);
        Assert.Equal("+525512345678", cambio.TelefonoWhatsapp);
        Assert.True(cambio.OptIn);
        Assert.Equal(FechaOptIn.UtcDateTime, cambio.OptInFechaUtc);
        Assert.Equal(1, cambio.Version);
    }

    [Fact]
    public void OptInActivoSinOptInFecha_UsaOcurridoEnParaCumplirCheckSql()
    {
        var cambio = ReglasConsentimientoWhatsapp.Evaluar(
            versionActual: 1,
            versionEvento: 2,
            telefonoWhatsapp: "+525512345678",
            optIn: true,
            optInFecha: null,
            ocurridoEn: Ocurrido);

        Assert.NotNull(cambio);
        Assert.True(cambio.OptIn);
        Assert.Equal(Ocurrido.UtcDateTime, cambio.OptInFechaUtc);
    }

    [Fact]
    public void OptInRevocado_LimpiaFechaSiVieneNullYActualizaVersion()
    {
        var cambio = ReglasConsentimientoWhatsapp.Evaluar(
            versionActual: 1,
            versionEvento: 2,
            telefonoWhatsapp: null,
            optIn: false,
            optInFecha: null,
            ocurridoEn: Ocurrido);

        Assert.NotNull(cambio);
        Assert.Null(cambio.TelefonoWhatsapp);
        Assert.False(cambio.OptIn);
        Assert.Null(cambio.OptInFechaUtc);
        Assert.Equal(2, cambio.Version);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    public void VersionIgualOMenor_SeIgnora(long versionActual, long versionEvento)
    {
        var cambio = ReglasConsentimientoWhatsapp.Evaluar(
            versionActual,
            versionEvento,
            "+525512345678",
            true,
            FechaOptIn,
            Ocurrido);

        Assert.Null(cambio);
    }
}