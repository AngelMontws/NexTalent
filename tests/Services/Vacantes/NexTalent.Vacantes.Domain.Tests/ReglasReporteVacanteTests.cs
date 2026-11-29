using NexTalent.Vacantes.Domain;
using Xunit;

namespace NexTalent.Vacantes.Domain.Tests;

public sealed class ReglasReporteVacanteTests
{
    [Theory]
    [InlineData("PideDinero", "PideDinero")]
    [InlineData("pidedinero", "PideDinero")]
    [InlineData(" VacanteFalsa ", "VacanteFalsa")]
    [InlineData("discriminatoria", "Discriminatoria")]
    [InlineData("Otro", "Otro")]
    public void NormalizarMotivo_AceptaMotivosValidosSinImportarMayusculas(string entrada, string esperado)
    {
        Assert.Equal(esperado, ReglasReporteVacante.NormalizarMotivo(entrada));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Spam")]
    public void NormalizarMotivo_RechazaMotivosInvalidos(string? entrada)
    {
        Assert.Null(ReglasReporteVacante.NormalizarMotivo(entrada));
    }

    [Fact]
    public void ValidarDetalle_RechazaMasDe500Caracteres()
    {
        Assert.Null(ReglasReporteVacante.ValidarDetalle(null));
        Assert.Null(ReglasReporteVacante.ValidarDetalle(new string('a', 500)));
        Assert.NotNull(ReglasReporteVacante.ValidarDetalle(new string('a', 501)));
    }

    [Theory]
    [InlineData("Candidato", true)]
    [InlineData("Reclutador", true)]
    [InlineData("Administrador", false)]
    [InlineData(null, false)]
    public void PuedeReportarRol_SoloPermiteCandidatoOReclutador(string? rol, bool esperado)
    {
        Assert.Equal(esperado, ReglasReporteVacante.PuedeReportarRol(rol));
    }

    [Theory]
    [InlineData("Publicada", 1, false)]
    [InlineData("Publicada", 2, false)]
    [InlineData("Publicada", 3, true)]
    [InlineData("Publicada", 4, true)]
    [InlineData("OcultaPorReportes", 3, false)]
    [InlineData("Cerrada", 3, false)]
    public void DebeOcultarPorReportes_OcultaAlTercerReporteSoloSiEstaPublicada(
        string estado, int totalReportes, bool esperado)
    {
        Assert.Equal(esperado, ReglasReporteVacante.DebeOcultarPorReportes(estado, totalReportes));
    }
}