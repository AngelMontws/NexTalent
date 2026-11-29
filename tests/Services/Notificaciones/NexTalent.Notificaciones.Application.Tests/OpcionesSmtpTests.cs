using Microsoft.Extensions.Configuration;
using NexTalent.Notificaciones.Infrastructure;

namespace NexTalent.Notificaciones.Application.Tests;

/// <summary>Correo real por SMTP solo si hay host, usuario y contraseña; si no, se usa el simulador.</summary>
public sealed class OpcionesSmtpTests
{
    private static IConfiguration Config(params (string Clave, string? Valor)[] valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores.Select(v => KeyValuePair.Create($"Smtp:{v.Clave}", v.Valor))).Build();

    [Fact]
    public void SinDatos_UsaElSimulador() =>
        Assert.Null(OpcionesSmtp.Leer(Config(("Host", ""), ("User", ""), ("Password", ""))));

    [Fact]
    public void SinContrasena_UsaElSimulador() =>
        Assert.Null(OpcionesSmtp.Leer(Config(("Host", "smtp.gmail.com"), ("User", "a@gmail.com"))));

    [Fact]
    public void ConDatos_QuitaEspaciosDeLaContrasenaYUsaValoresPorDefecto()
    {
        var o = OpcionesSmtp.Leer(Config(("Host", "smtp.gmail.com"), ("User", "a@gmail.com"), ("Password", "abcd efgh ijkl mnop"), ("Port", "")));

        Assert.NotNull(o);
        Assert.Equal("abcdefghijklmnop", o.Contrasena);
        Assert.Equal(587, o.Puerto);
        Assert.Equal("a@gmail.com", o.Remitente);
        Assert.Equal("NexTalent", o.NombreRemitente);
    }

    [Theory]
    [InlineData("reclutador1@empresa1.mx", true)]
    [InlineData("candidato1@nextalent.mx", true)]
    [InlineData("alguien@EJEMPLO.com", true)]
    [InlineData("persona@gmail.com", false)]
    public void CuentasSembradas_SeSimulanEnLugarDeRebotar(string email, bool simulado)
    {
        var o = OpcionesSmtp.Leer(Config(("Host", "smtp.gmail.com"), ("User", "a@gmail.com"), ("Password", "x")));
        Assert.Equal(simulado, o!.EsSimulado(email));
    }
}
