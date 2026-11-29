using NexTalent.Identidad.Application;

namespace NexTalent.Identidad.Domain.Tests;

/// <summary>Validación del PUT /perfil/me: datos básicos, CURP y domicilio (opcionales).</summary>
public class ValidadorPerfilTests
{
    private static ActualizarPerfilRequest Solicitud(DatosSensiblesRequest? sensibles = null) =>
        new("Ana Sofia", "Lopez", null, 24, null, "Monterrey, Nuevo Leon", null, null, [], sensibles);

    private static DatosSensiblesRequest Domicilio(string? curp = "LOHA020315MNLPRN09", string? cp = "64000") =>
        new(curp, "Av. Constitucion", "120", "Centro", "Monterrey", "Nuevo Leon", cp);

    [Fact]
    public void SinSensibles_EsValidoYNoLosCambia()
    {
        var r = ValidadorPerfil.Validar(Solicitud());

        Assert.Empty(r.Errores);
        Assert.Null(r.Datos!.Sensibles);
    }

    [Fact]
    public void ConDomicilioCompleto_EsValido_YLaCurpQuedaEnMayusculas()
    {
        var r = ValidadorPerfil.Validar(Solicitud(Domicilio(curp: "loha020315mnlprn09")));

        Assert.Empty(r.Errores);
        Assert.Equal("LOHA020315MNLPRN09", r.Datos!.Sensibles!.Curp);
        Assert.Equal("64000", r.Datos.Sensibles.CodigoPostal);
    }

    [Theory]
    [InlineData("LOHA020315")]
    [InlineData("LOHA020315XNLPRN09")]
    [InlineData("1234567890123456789")]
    public void CurpMalFormada_EsRechazada(string curp)
    {
        var r = ValidadorPerfil.Validar(Solicitud(Domicilio(curp: curp)));

        Assert.Contains("curp", r.Errores.Keys);
        Assert.Null(r.Datos);
    }

    [Theory]
    [InlineData("6400")]
    [InlineData("64A00")]
    public void CodigoPostalMalFormado_EsRechazado(string cp)
    {
        var r = ValidadorPerfil.Validar(Solicitud(Domicilio(cp: cp)));

        Assert.Contains("codigoPostal", r.Errores.Keys);
    }

    [Fact]
    public void CamposVaciosDelDomicilio_QuedanEnNull()
    {
        var r = ValidadorPerfil.Validar(Solicitud(new DatosSensiblesRequest(" ", "", null, null, null, null, "")));

        Assert.Empty(r.Errores);
        Assert.Null(r.Datos!.Sensibles!.Curp);
        Assert.Null(r.Datos.Sensibles.CodigoPostal);
    }
}
