namespace NexTalent.Notificaciones.Application.Tests;

/// <summary>HU-07.02 / P-01: alerta de vacantes por WhatsApp.</summary>
public class ServicioAlertasVacantesTests
{
    // 28 nov 2026, 15:00 UTC = 9:00 en el centro de México.
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private sealed class Reloj(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    private sealed class Registro : IRegistroAlertas
    {
        public List<DestinatarioAlerta> Destinatarios { get; } = [];
        public List<AlertaEnviada> Registradas { get; } = [];

        public Task<IReadOnlyList<DestinatarioAlerta>> DestinatariosAsync(Guid? soloUsuario, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DestinatarioAlerta>>(Destinatarios.Where(d => soloUsuario is null || d.UsuarioId == soloUsuario).ToList());

        public Task RegistrarAsync(AlertaEnviada alerta, CancellationToken ct)
        {
            Registradas.Add(alerta);
            return Task.CompletedTask;
        }
    }

    private sealed class Sugerencias : ISugerenciasVacantes
    {
        public List<VacanteSugerida> Lista { get; } = [];
        public IReadOnlyCollection<Guid>? UltimasExcluidas { get; private set; }

        public Task<IReadOnlyList<VacanteSugerida>> SugerirAsync(Guid candidatoId, IReadOnlyCollection<Guid> yaEnviadas, CancellationToken ct)
        {
            UltimasExcluidas = yaEnviadas;
            return Task.FromResult<IReadOnlyList<VacanteSugerida>>(Lista.Where(v => !yaEnviadas.Contains(v.VacanteId)).Take(3).ToList());
        }
    }

    private sealed class WhatsappFalso : IWhatsapp
    {
        public bool Falla { get; set; }
        public List<(string Telefono, string Plantilla, string Texto)> Enviados { get; } = [];

        public Task<ResultadoEnvio> EnviarPlantillaAsync(string telefono, string plantilla, string texto, CancellationToken ct)
        {
            if (Falla)
            {
                return Task.FromResult(ResultadoEnvio.Fallo("131049"));
            }

            Enviados.Add((telefono, plantilla, texto));
            return Task.FromResult(ResultadoEnvio.Ok($"wamid.{Enviados.Count}"));
        }

        public Task<ResultadoEnvio> EnviarCodigoAsync(string telefono, string codigo, CancellationToken ct) => throw new NotSupportedException();
        public Task<ResultadoEnvio> EnviarTextoAsync(string telefono, string texto, CancellationToken ct) => throw new NotSupportedException();
    }

    private readonly Registro _registro = new();
    private readonly Sugerencias _sugerencias = new();
    private readonly WhatsappFalso _whatsapp = new();
    private readonly ServicioAlertasVacantes _servicio;
    private readonly Guid _ana = Guid.NewGuid();

    public ServicioAlertasVacantesTests()
    {
        _servicio = new(_registro, _sugerencias, _whatsapp, new Reloj(Ahora));
        for (var i = 1; i <= 4; i++)
        {
            _sugerencias.Lista.Add(new VacanteSugerida(Guid.NewGuid(), $"Vacante {i}", $"Empresa {i}", 18000, 24000, "Bruto", 100m));
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void Destinatario(string frecuencia, DateTimeOffset? ultima = null, params Guid[] yaEnviadas) =>
        _registro.Destinatarios.Add(new DestinatarioAlerta(_ana, "+525512345678", frecuencia, ultima, yaEnviadas));

    [Theory]
    [InlineData("Diaria", null, true)]
    [InlineData("Semanal", null, true)]
    [InlineData("Ninguna", null, false)]
    [InlineData("Diaria", "2026-11-28T14:00:00Z", false)] // hoy mismo a las 8:00 de México
    [InlineData("Diaria", "2026-11-28T05:59:00Z", true)]  // ayer 23:59 de México, aunque en UTC ya es hoy
    [InlineData("Semanal", "2026-11-22T15:00:00Z", false)] // hace 6 días
    [InlineData("Semanal", "2026-11-21T15:00:00Z", true)]  // hace 7 días
    public void TocaEnviar_RespetaLaFrecuenciaEnHoraDeMexico(string frecuencia, string? ultima, bool esperado) =>
        Assert.Equal(esperado, ServicioAlertasVacantes.TocaEnviar(frecuencia, ultima is null ? null : DateTimeOffset.Parse(ultima), Ahora));

    [Fact]
    public async Task EnviaMaximoTresVacantes_YRegistraUnBotonPorCadaUna()
    {
        Destinatario("Diaria");

        Assert.Equal(1, await _servicio.EnviarAsync(null, false, Ct));

        var (telefono, plantilla, texto) = Assert.Single(_whatsapp.Enviados);
        Assert.Equal(("+525512345678", "P-01"), (telefono, plantilla));
        Assert.Contains("Vacante 3", texto);
        Assert.DoesNotContain("Vacante 4", texto);
        var alerta = Assert.Single(_registro.Registradas);
        Assert.Equal("wamid.1", alerta.IdAlerta);
        Assert.Equal(["Postularme 1", "Postularme 2", "Postularme 3"], alerta.Botones.Select(b => b.Boton));
    }

    [Fact]
    public async Task PideExcluirLasYaEnviadas()
    {
        var yaEnviada = _sugerencias.Lista[0].VacanteId;
        Destinatario("Semanal", null, yaEnviada);

        await _servicio.EnviarAsync(null, false, Ct);

        Assert.Contains(yaEnviada, _sugerencias.UltimasExcluidas!);
        Assert.DoesNotContain("Vacante 1", _whatsapp.Enviados[0].Texto);
    }

    [Fact]
    public async Task SinVacantesNuevas_NoEnviaNada()
    {
        _sugerencias.Lista.Clear();
        Destinatario("Diaria");

        Assert.Equal(0, await _servicio.EnviarAsync(null, false, Ct));
        Assert.Empty(_whatsapp.Enviados);
    }

    [Fact]
    public async Task SiFallaElEnvio_NoLaRegistra()
    {
        _whatsapp.Falla = true;
        Destinatario("Diaria");

        Assert.Equal(0, await _servicio.EnviarAsync(null, false, Ct));
        Assert.Empty(_registro.Registradas);
    }

    [Fact]
    public async Task YaSeEnvioHoy_SoloElSimuladorPuedeForzarla()
    {
        Destinatario("Diaria", Ahora.AddHours(-1));

        Assert.Equal(0, await _servicio.EnviarAsync(null, false, Ct));
        Assert.Equal(1, await _servicio.EnviarAsync(_ana, true, Ct));
    }

    [Fact]
    public void Texto_SoloTextoConSalarioEmpresaYAvisoDeSeguridad()
    {
        var texto = ServicioAlertasVacantes.Texto([new VacanteSugerida(Guid.NewGuid(), "Backend .NET Jr.", "Empresa 1", 18000, 24000, "Bruto", 100m)]);

        Assert.Contains("Backend .NET Jr.", texto);
        Assert.Contains("Empresa 1 (empresa verificada)", texto);
        Assert.Contains("$18,000", texto);
        Assert.Contains("$24,000", texto);
        Assert.Contains("«Postularme»", texto);
        Assert.Contains("nunca te pide dinero", texto);
        Assert.DoesNotContain("http", texto);
    }

    [Fact]
    public void Boton_UnaVacanteUsaElTextoExacto() =>
        Assert.Equal(["Postularme", "Postularme 2"], new[] { ServicioAlertasVacantes.Boton(1, 1), ServicioAlertasVacantes.Boton(2, 3) });
}
