using System.Text;
using NexTalent.Identidad.Application;

namespace NexTalent.Identidad.Domain.Tests;

/// <summary>HU-02.02 criterio 4: CV solo en PDF y de máximo 2 MB.</summary>
public class ReglasCvTests
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7");

    [Fact]
    public void PdfDentroDelLimite_EsValido() => Assert.Null(ReglasCv.Validar(150_000, Pdf));

    [Fact]
    public void Exactamente2Mb_EsValido() => Assert.Null(ReglasCv.Validar(ReglasCv.TamanoMaximo, Pdf));

    [Fact]
    public void MasDe2Mb_SeRechazaConElMotivo() =>
        Assert.Contains("2 MB", ReglasCv.Validar(ReglasCv.TamanoMaximo + 1, Pdf));

    [Theory]
    [InlineData("PK\u0003\u0004")]   // .docx (zip)
    [InlineData("\u0089PNG")]       // imagen renombrada a .pdf
    [InlineData("%PD")]             // incompleto
    public void NoEsPdf_SeRechaza(string inicio) =>
        Assert.Equal("Solo se aceptan archivos PDF.", ReglasCv.Validar(1000, Encoding.Latin1.GetBytes(inicio)));

    [Fact]
    public void Vacio_SeRechaza() => Assert.NotNull(ReglasCv.Validar(0, []));
}
