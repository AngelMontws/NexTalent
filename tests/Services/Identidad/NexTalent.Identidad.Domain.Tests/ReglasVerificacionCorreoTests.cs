using NexTalent.Identidad.Application.Auth;

namespace NexTalent.Identidad.Domain.Tests;

/// <summary>HU-01.01 criterio 3: token de verificación de correo con vigencia de 24 horas y un solo uso.</summary>
public class ReglasVerificacionCorreoTests
{
    private static readonly DateTime Ahora = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void GenerarTokenPlano_EsUrlSafeYDistintoCadaVez()
    {
        var t1 = ReglasVerificacionCorreo.GenerarTokenPlano();
        var t2 = ReglasVerificacionCorreo.GenerarTokenPlano();

        Assert.NotEqual(t1, t2);
        Assert.DoesNotContain("+", t1);
        Assert.DoesNotContain("/", t1);
        Assert.DoesNotContain("=", t1);
        Assert.True(t1.Length >= 32);
    }

    [Fact]
    public void HashearToken_EsDeterministicoYEnHexSha256()
    {
        var h1 = ReglasVerificacionCorreo.HashearToken("mi-token-123");
        var h2 = ReglasVerificacionCorreo.HashearToken(" mi-token-123 ");

        Assert.Equal(64, h1.Length);
        Assert.Equal(h1, h2);
    }

    [Fact]
    public void Evaluar_TokenSinUsarAntesDe24Horas_EsValido()
    {
        var expira = Ahora.Add(ReglasVerificacionCorreo.Vigencia);
        var estado = ReglasVerificacionCorreo.Evaluar(usadoEnUtc: null, expiraEnUtc: expira, ahoraUtc: Ahora.AddHours(23));

        Assert.Equal(EstadoTokenVerificacion.Valido, estado);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Evaluar_TokenEnOAfterExpiracion_EsExpirado(int minutosDespues)
    {
        var expira = Ahora;
        var estado = ReglasVerificacionCorreo.Evaluar(
            usadoEnUtc: null,
            expiraEnUtc: expira,
            ahoraUtc: expira.AddMinutes(minutosDespues));

        Assert.Equal(EstadoTokenVerificacion.Expirado, estado);
    }

    [Fact]
    public void Evaluar_TokenYaUsado_EsYaUsadoInclusoSiNoExpiro()
    {
        var estado = ReglasVerificacionCorreo.Evaluar(
            usadoEnUtc: Ahora.AddMinutes(-5),
            expiraEnUtc: Ahora.AddHours(20),
            ahoraUtc: Ahora);

        Assert.Equal(EstadoTokenVerificacion.YaUsado, estado);
    }
}