using NexTalent.Vacantes.Domain;

namespace NexTalent.Vacantes.Domain.Tests;

/// <summary>HU-04.01 y HU-04.02: validacion de filtros de busqueda de vacantes.</summary>
public sealed class ReglasBusquedaVacantesTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(18000, true)]
    [InlineData(0, false)]
    [InlineData(-500, false)]
    public void EsSalarioMinimoValido_ValidaPositivoONull(double? monto, bool esperado)
    {
        decimal? valor = monto is null ? null : (decimal)monto.Value;
        Assert.Equal(esperado, ReglasBusquedaVacantes.EsSalarioMinimoValido(valor));
    }

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("   ", true, null)]
    [InlineData("presencial", true, "Presencial")]
    [InlineData("Hibrido", true, "Hibrido")]
    [InlineData("REMOTO", true, "Remoto")]
    [InlineData("Mixto", false, null)]
    public void TryNormalizarModalidad_NormalizaORechaza(
        string? entrada, bool esperadoValido, string? esperadoCanonica)
    {
        var ok = ReglasBusquedaVacantes.TryNormalizarModalidad(entrada, out var canonica);

        Assert.Equal(esperadoValido, ok);
        Assert.Equal(esperadoCanonica, canonica);
    }

    [Fact]
    public void TryLeerHabilidades_AceptaGuidSoloYConNivel()
    {
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();

        var ok = ReglasBusquedaVacantes.TryLeerHabilidades([id1.ToString(), $"{id2}:2"], out var filtros);

        Assert.True(ok);
        Assert.Equal(2, filtros.Count);
        Assert.Equal(id1, filtros[0].HabilidadId);
        Assert.Null(filtros[0].NivelMinimo);
        Assert.Equal(id2, filtros[1].HabilidadId);
        Assert.Equal((byte)2, filtros[1].NivelMinimo);
    }

    [Theory]
    [InlineData("no-es-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("44444444-4444-4444-4444-444444444401:0")]
    [InlineData("44444444-4444-4444-4444-444444444401:4")]
    [InlineData("44444444-4444-4444-4444-444444444401:abc")]
    public void TryLeerHabilidades_RechazaFormatoONivelInvalido(string entrada)
    {
        var ok = ReglasBusquedaVacantes.TryLeerHabilidades([entrada], out _);
        Assert.False(ok);
    }

    [Fact]
    public void TryLeerHabilidades_RechazaMasDe15Habilidades()
    {
        var entrada = Enumerable.Range(0, 16).Select(_ => Guid.NewGuid().ToString()).ToArray();
        Assert.False(ReglasBusquedaVacantes.TryLeerHabilidades(entrada, out _));
    }

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(3, 3)]
    public void NormalizarPagina_MinimoUno(int entrada, int esperado) =>
        Assert.Equal(esperado, ReglasBusquedaVacantes.NormalizarPagina(entrada));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(20, 20)]
    [InlineData(100, 50)]
    public void NormalizarTamanoPagina_LimitaEntre1Y50(int entrada, int esperado) =>
        Assert.Equal(esperado, ReglasBusquedaVacantes.NormalizarTamanoPagina(entrada));
}