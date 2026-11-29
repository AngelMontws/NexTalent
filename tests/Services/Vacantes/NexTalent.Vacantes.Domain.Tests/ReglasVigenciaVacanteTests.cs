namespace NexTalent.Vacantes.Domain.Tests;

/// <summary>HU-03.03 y RN-04: caducidad a 30 dias, aviso a los 27 dias, renovacion y cierre manual.</summary>
public class ReglasVigenciaVacanteTests
{
    private static readonly DateTime Ahora = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    public void DebeEnviarRecordatorio_SoloEntre0Y3DiasAntesDeExpirar(int diasRestantes, bool esperado)
    {
        var expira = Ahora.AddDays(diasRestantes);

        var resultado = ReglasVigenciaVacante.DebeEnviarRecordatorio(
            "Publicada", recordatorioEnviado: false, expira, Ahora);

        Assert.Equal(esperado, resultado);
    }

    [Fact]
    public void DebeEnviarRecordatorio_SiYaSeEnvio_DevuelveFalse()
    {
        var resultado = ReglasVigenciaVacante.DebeEnviarRecordatorio(
            "Publicada", recordatorioEnviado: true, Ahora.AddDays(2), Ahora);

        Assert.False(resultado);
    }

    [Theory]
    [InlineData("Borrador")]
    [InlineData("Cerrada")]
    [InlineData("Caducada")]
    [InlineData("OcultaPorReportes")]
    public void DebeEnviarRecordatorio_EstadoNoPublicado_DevuelveFalse(string estado)
    {
        var resultado = ReglasVigenciaVacante.DebeEnviarRecordatorio(
            estado, recordatorioEnviado: false, Ahora.AddDays(2), Ahora);

        Assert.False(resultado);
    }

    [Theory]
    [InlineData("Publicada", 0, true)]
    [InlineData("Publicada", -1, true)]
    [InlineData("Publicada", 1, false)]
    [InlineData("Cerrada", -1, false)]
    public void DebeCaducar_SoloPublicadasConExpiracionVencida(string estado, int dias, bool esperado)
    {
        var resultado = ReglasVigenciaVacante.DebeCaducar(estado, Ahora.AddDays(dias), Ahora);

        Assert.Equal(esperado, resultado);
    }

    [Fact]
    public void CalcularNuevaExpiracion_SiAunNoExpira_Suma30DiasDesdeExpiracionActual()
    {
        var expiraActual = Ahora.AddDays(5);

        var nueva = ReglasVigenciaVacante.CalcularNuevaExpiracion(expiraActual, Ahora);

        Assert.Equal(expiraActual.AddDays(30), nueva);
    }

    [Fact]
    public void CalcularNuevaExpiracion_SiYaExpiroONull_Suma30DiasDesdeAhora()
    {
        Assert.Equal(Ahora.AddDays(30), ReglasVigenciaVacante.CalcularNuevaExpiracion(Ahora.AddDays(-2), Ahora));
        Assert.Equal(Ahora.AddDays(30), ReglasVigenciaVacante.CalcularNuevaExpiracion(null, Ahora));
    }

    [Theory]
    [InlineData("Publicada", true)]
    [InlineData("Cerrada", true)]
    [InlineData("Caducada", true)]
    [InlineData("Borrador", false)]
    [InlineData("OcultaPorReportes", false)]
    public void PuedeRenovar_ValidaEstadosPermitidos(string estado, bool esperado) =>
        Assert.Equal(esperado, ReglasVigenciaVacante.PuedeRenovar(estado));

    [Theory]
    [InlineData("Publicada", true)]
    [InlineData("OcultaPorReportes", true)]
    [InlineData("Borrador", false)]
    [InlineData("Cerrada", false)]
    [InlineData("Caducada", false)]
    public void PuedeCerrar_ValidaEstadosPermitidos(string estado, bool esperado) =>
        Assert.Equal(esperado, ReglasVigenciaVacante.PuedeCerrar(estado));
}