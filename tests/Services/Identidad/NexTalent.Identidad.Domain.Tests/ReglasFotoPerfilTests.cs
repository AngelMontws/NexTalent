using System.Text;
using NexTalent.Identidad.Application;

namespace NexTalent.Identidad.Domain.Tests;

/// <summary>Foto de perfil: solo JPG, PNG o WebP reales y de máximo 100 KB.</summary>
public class ReglasFotoPerfilTests
{
    private static byte[] Con(byte[] inicio, int tamano)
    {
        var contenido = new byte[tamano];
        inicio.CopyTo(contenido, 0);
        return contenido;
    }

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Webp = Encoding.ASCII.GetBytes("RIFF\0\0\0\0WEBPVP8 ");

    [Fact]
    public void Jpeg_EsValido() => Assert.Equal(("image/jpeg", (string?)null), ReglasFotoPerfil.Validar(Con(Jpeg, 20_000)));

    [Fact]
    public void Png_EsValido() => Assert.Equal("image/png", ReglasFotoPerfil.Validar(Con(Png, 20_000)).Tipo);

    [Fact]
    public void Webp_EsValido() => Assert.Equal("image/webp", ReglasFotoPerfil.Validar(Con(Webp, 20_000)).Tipo);

    [Fact]
    public void Exactamente100Kb_EsValido() => Assert.Null(ReglasFotoPerfil.Validar(Con(Jpeg, ReglasFotoPerfil.TamanoMaximo)).Motivo);

    [Fact]
    public void MasDe100Kb_SeRechaza() =>
        Assert.Contains("100 KB", ReglasFotoPerfil.Validar(Con(Jpeg, ReglasFotoPerfil.TamanoMaximo + 1)).Motivo);

    [Fact]
    public void Vacia_SeRechaza() => Assert.NotNull(ReglasFotoPerfil.Validar([]).Motivo);

    [Fact]
    public void OtroFormato_SeRechaza() =>
        Assert.Contains("JPG, PNG o WebP", ReglasFotoPerfil.Validar(Encoding.ASCII.GetBytes("%PDF-1.7 no es imagen")).Motivo);
}
