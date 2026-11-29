using NexTalent.Identidad.Domain;
using Xunit;

namespace NexTalent.Identidad.Domain.Tests;

public sealed class ReglasCompletitudPerfilTests
{
    [Fact]
    public void Calcular_PerfilCompleto_Retorna100()
    {
        var pct = ReglasCompletitudPerfil.Calcular(
            tieneNombre: true,
            tieneContacto: true,
            ocupacion: "Ingeniero",
            ubicacion: "Ciudad de Mexico",
            salarioEsperado: 22000m,
            modalidadPreferida: "Hibrido",
            cantidadHabilidades: 3);

        Assert.Equal((byte)100, pct);
    }

    [Fact]
    public void Calcular_SoloNombreYContacto_Retorna25()
    {
        var pct = ReglasCompletitudPerfil.Calcular(
            tieneNombre: true,
            tieneContacto: true,
            ocupacion: null,
            ubicacion: " ",
            salarioEsperado: null,
            modalidadPreferida: null,
            cantidadHabilidades: 1);

        Assert.Equal((byte)25, pct);
    }

    [Theory]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    [InlineData(true, true, 25)]
    public void Calcular_RequiereNombreYContactoParaSumarBloqueInicial(
        bool tieneNombre, bool tieneContacto, byte esperado)
    {
        var pct = ReglasCompletitudPerfil.Calcular(
            tieneNombre,
            tieneContacto,
            ocupacion: null,
            ubicacion: null,
            salarioEsperado: null,
            modalidadPreferida: null,
            cantidadHabilidades: 0);

        Assert.Equal(esperado, pct);
    }

    [Theory]
    [InlineData(0, 75)]
    [InlineData(2, 75)]
    [InlineData(3, 100)]
    [InlineData(5, 100)]
    public void Calcular_HabilidadesSuman25SoloDesdeTres(int cantidadHabilidades, byte esperado)
    {
        var pct = ReglasCompletitudPerfil.Calcular(
            tieneNombre: true,
            tieneContacto: true,
            ocupacion: "Analista",
            ubicacion: "Monterrey",
            salarioEsperado: 18000m,
            modalidadPreferida: "Remoto",
            cantidadHabilidades: cantidadHabilidades);

        Assert.Equal(esperado, pct);
    }
}