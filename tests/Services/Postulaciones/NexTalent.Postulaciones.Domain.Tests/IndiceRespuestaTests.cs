namespace NexTalent.Postulaciones.Domain.Tests;

/// <summary>HU-05.03 c3: misma regla que postulaciones.vw_IndiceRespuestaEmpresa.</summary>
public class IndiceRespuestaTests
{
    private static readonly DateTimeOffset Fecha = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reclutador = Guid.NewGuid();

    private static Postulacion Nueva() =>
        Postulacion.Crear(Guid.NewGuid(), "F-1", Guid.NewGuid(), Guid.NewGuid(), new(100m, 1, 1, 0), true, Fecha);

    [Fact]
    public void SinPostulaciones_EsCero() =>
        Assert.Equal(new ResultadoIndiceRespuesta(0, 0, 0m), IndiceRespuesta.Calcular([]));

    [Fact]
    public void Enviada_NoCuentaComoRespondida() => Assert.False(IndiceRespuesta.EsRespondida(Nueva()));

    [Fact]
    public void AbrirElPerfil_YaEsRespuesta()
    {
        var p = Nueva();
        p.AbrirPerfil(Reclutador, Fecha);

        Assert.True(IndiceRespuesta.EsRespondida(p));
    }

    [Fact]
    public void DescarteDelReclutador_EsRespuesta()
    {
        var p = Nueva();
        p.Mover(EstadoPostulacion.NoSeleccionado, Reclutador, true, "No cumple", Fecha);

        Assert.True(IndiceRespuesta.EsRespondida(p));
    }

    [Fact]
    public void CierreAutomaticoPorVacanteCerrada_NoCuenta()
    {
        var p = Nueva();
        p.CerrarPorVacante(null, Fecha);

        Assert.Equal(EstadoPostulacion.NoSeleccionado, p.EstadoActual);
        Assert.False(IndiceRespuesta.EsRespondida(p));
    }

    [Fact]
    public void Porcentaje_ConDosDecimales()
    {
        var vista = Nueva();
        vista.AbrirPerfil(Reclutador, Fecha);
        var entrevista = Nueva();
        entrevista.Mover(EstadoPostulacion.Entrevista, Reclutador, true, null, Fecha);
        var cerrada = Nueva();
        cerrada.CerrarPorVacante(null, Fecha);

        // 2 respondidas de 4: la enviada y la cerrada por el sistema no cuentan.
        Assert.Equal(new ResultadoIndiceRespuesta(4, 2, 50m), IndiceRespuesta.Calcular([vista, entrevista, cerrada, Nueva()]));
        // 2 de 3 = 66.666… → 66.67
        Assert.Equal(66.67m, IndiceRespuesta.Calcular([vista, entrevista, Nueva()]).Porcentaje);
    }
}
