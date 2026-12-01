using NexTalent.Identidad.Application;

namespace NexTalent.Identidad.Domain.Tests;

/// <summary>HU-01.02 (RFC y aprobación de reclutadores) y HU-08.01 (motivo obligatorio al verificar).</summary>
public class ReglasEmpresaTests
{
    [Theory]
    [InlineData("ABC010203XY1")]   // persona moral, 12
    [InlineData("ABCD010203XY1")]  // persona física, 13
    [InlineData("ÑA&000229AB1")]   // Ñ y & permitidos; 29 de febrero de 2000 sí existe
    public void Formato_PersonaMoralYFisica(string rfc) => Assert.Null(ReglasEmpresa.ValidarRfc(rfc));

    [Theory]
    [InlineData("AB010203XY1")]     // 11
    [InlineData("ABCDE010203XY1")]  // 14
    [InlineData("ABC0102X3XY1")]    // fecha con letra
    [InlineData("")]
    public void Formato_Invalido(string rfc) => Assert.Contains("12 caracteres", ReglasEmpresa.ValidarRfc(rfc));

    [Theory]
    [InlineData("ABC011303XY1")]  // mes 13
    [InlineData("ABC010232XY1")]  // día 32
    [InlineData("ABC010229XY1")]  // 29 de febrero de 2001 no existe
    public void Fecha_Invalida(string rfc) => Assert.Contains("fecha", ReglasEmpresa.ValidarRfc(rfc));

    [Fact]
    public void Normalizar_MayusculasSinEspaciosNiGuiones() =>
        Assert.Equal("ABC010203XY1", ReglasEmpresa.NormalizarRfc(" abc-010203 xy1 "));

    [Theory]
    [InlineData(null, false)]
    [InlineData("  ok ", false)]
    [InlineData("Documentos completos", true)]
    public void Motivo_MinimoCincoCaracteres(string? motivo, bool valido) =>
        Assert.Equal(valido, ReglasEmpresa.ValidarMotivo(motivo) is null);

    [Fact]
    public void Motivo_MaximoQuinientos() =>
        Assert.NotNull(ReglasEmpresa.ValidarMotivo(new string('x', ReglasEmpresa.MotivoMaximo + 1)));

    [Fact]
    public void EvaluarAprobacionReclutador_EmpresaAprobadaYReclutadorPendiente_RetornaAprobado() =>
        Assert.Equal(
            ResultadoAprobacionReclutador.Aprobado,
            ReglasEmpresa.EvaluarAprobacionReclutador(true, ReglasEmpresa.Aprobada, false));

    [Fact]
    public void EvaluarAprobacionReclutador_ReclutadorYaAprobado_RetornaYaAprobado() =>
        Assert.Equal(
            ResultadoAprobacionReclutador.YaAprobado,
            ReglasEmpresa.EvaluarAprobacionReclutador(true, ReglasEmpresa.Aprobada, true));

    [Theory]
    [InlineData(false, ReglasEmpresa.Pendiente)]
    [InlineData(false, ReglasEmpresa.Rechazada)]
    [InlineData(true, ReglasEmpresa.Pendiente)]
    [InlineData(false, ReglasEmpresa.Aprobada)]
    public void EvaluarAprobacionReclutador_EmpresaNoAprobada_RetornaEmpresaNoAprobada(
        bool verificada, string estado) =>
        Assert.Equal(
            ResultadoAprobacionReclutador.EmpresaNoAprobada,
            ReglasEmpresa.EvaluarAprobacionReclutador(verificada, estado, false));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("https://www.empresa1.mx", true)]
    [InlineData("https://nextalent.mx/empleos", true)]
    [InlineData("www.empresa1.mx", false)]
    [InlineData("http://www.empresa1.mx", false)]
    [InlineData("https://localhost", false)]
    public void ValidarSitioWeb_ExigeHttpsConDominio(string? url, bool valido) =>
        Assert.Equal(valido, ReglasEmpresa.ValidarSitioWeb(url) is null);
}