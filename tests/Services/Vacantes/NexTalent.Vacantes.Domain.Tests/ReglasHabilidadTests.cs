namespace NexTalent.Vacantes.Domain.Tests;

/// <summary>HU-02.01 criterio 4: proponer habilidades que no están en el catálogo.</summary>
public class ReglasHabilidadTests
{
    [Theory]
    [InlineData("  Power   BI ", "Power BI")]
    [InlineData("C#", "C#")]
    [InlineData(null, "")]
    public void Normalizar_QuitaEspaciosDeMas(string? entrada, string esperado) =>
        Assert.Equal(esperado, ReglasHabilidad.Normalizar(entrada));

    [Theory]
    [InlineData("Python")]
    [InlineData("C# / .NET")]
    [InlineData("Node.js")]
    [InlineData("Inglés (B2)")]
    [InlineData("C++")]
    public void Validar_NombresValidos(string nombre) => Assert.Null(ReglasHabilidad.Validar(nombre));

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("<script>")]
    [InlineData("Excel; DROP TABLE")]
    public void Validar_NombresInvalidos(string nombre) => Assert.NotNull(ReglasHabilidad.Validar(nombre));

    [Fact]
    public void Validar_MasDe80Caracteres_EsInvalido() =>
        Assert.NotNull(ReglasHabilidad.Validar(new string('a', ReglasHabilidad.LongitudMaxima + 1)));

    [Theory]
    [InlineData("Atención a Clientes", "atencion a  clientes")]
    [InlineData("SQL Server", "sql server")]
    [InlineData("Diseño UX", "DISENO ux")]
    public void Clave_IgnoraMayusculasAcentosYEspacios(string a, string b) =>
        Assert.Equal(ReglasHabilidad.Clave(a), ReglasHabilidad.Clave(b));

    [Fact]
    public void Clave_DistingueHabilidadesDiferentes() =>
        Assert.NotEqual(ReglasHabilidad.Clave("C"), ReglasHabilidad.Clave("C#"));

    [Theory]
    [InlineData(null, "Otras")]
    [InlineData("   ", "Otras")]
    [InlineData(" Datos ", "Datos")]
    public void Categoria_PorDefectoOtras(string? entrada, string esperado) =>
        Assert.Equal(esperado, ReglasHabilidad.Categoria(entrada));
}
