using NexTalent.Vacantes.Domain;

namespace NexTalent.Vacantes.Domain.Tests;

/// <summary>HU-08.03: reglas puras de moderacion de habilidades y vacantes con bitacora.</summary>
public sealed class ReglasModeracionTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("  ok ", false)]
    [InlineData("Solicita deposito previo", true)]
    public void ValidarMotivo_ExigeMinimoCincoCaracteres(string? motivo, bool esperado) =>
        Assert.Equal(esperado, ReglasModeracion.ValidarMotivo(motivo) is null);

    [Fact]
    public void ValidarMotivo_RechazaMasDe500Caracteres() =>
        Assert.NotNull(ReglasModeracion.ValidarMotivo(new string('x', ReglasModeracion.MotivoMaximo + 1)));

    [Theory]
    [InlineData(null, true, "Pendiente")]
    [InlineData("", true, null)]
    [InlineData("   ", true, null)]
    [InlineData("pendiente", true, "Pendiente")]
    [InlineData("Aprobada", true, "Aprobada")]
    [InlineData("RECHAZADA", true, "Rechazada")]
    [InlineData("Otro", false, null)]
    public void NormalizarEstadoHabilidad_ValidaEstadosPermitidos(
        string? entrada, bool esperadoValido, string? esperadoEstado)
    {
        var resultado = ReglasModeracion.NormalizarEstadoHabilidad(entrada, out var valido);

        Assert.Equal(esperadoValido, valido);
        Assert.Equal(esperadoEstado, resultado);
    }

    [Theory]
    [InlineData(null, true, EstadoFiltroVacanteModeracion.OcultaPorReportes)]
    [InlineData("", true, EstadoFiltroVacanteModeracion.Todas)]
    [InlineData("Pendiente", true, EstadoFiltroVacanteModeracion.OcultaPorReportes)]
    [InlineData("OcultaPorReportes", true, EstadoFiltroVacanteModeracion.OcultaPorReportes)]
    [InlineData("Aprobada", true, EstadoFiltroVacanteModeracion.Publicada)]
    [InlineData("Publicada", true, EstadoFiltroVacanteModeracion.Publicada)]
    [InlineData("Rechazada", true, EstadoFiltroVacanteModeracion.Cerrada)]
    [InlineData("Cerrada", true, EstadoFiltroVacanteModeracion.Cerrada)]
    [InlineData("Invalido", false, EstadoFiltroVacanteModeracion.Todas)]
    public void TryNormalizarEstadoVacante_ValidaEstadosPermitidos(
        string? entrada, bool esperadoValido, EstadoFiltroVacanteModeracion esperadoFiltro)
    {
        var ok = ReglasModeracion.TryNormalizarEstadoVacante(entrada, out var filtro);

        Assert.Equal(esperadoValido, ok);
        Assert.Equal(esperadoFiltro, filtro);
    }

    [Theory]
    [InlineData("OcultaPorReportes", true)]
    [InlineData("Publicada", false)]
    [InlineData("Cerrada", false)]
    [InlineData("Borrador", false)]
    public void PuedeAprobarVacante_SoloOcultaPorReportes(string estado, bool esperado) =>
        Assert.Equal(esperado, ReglasModeracion.PuedeAprobarVacante(estado));

    [Theory]
    [InlineData("OcultaPorReportes", true)]
    [InlineData("Publicada", true)]
    [InlineData("Cerrada", false)]
    [InlineData("Borrador", false)]
    public void PuedeRechazarVacante_SoloOcultaOPublicada(string estado, bool esperado) =>
        Assert.Equal(esperado, ReglasModeracion.PuedeRechazarVacante(estado));
}