using NexTalent.Postulaciones.Domain;

namespace NexTalent.Postulaciones.Application.Tests;

/// <summary>HU-07.02: qué vacantes van en la alerta de WhatsApp (P-01).</summary>
public class ServicioAlertasTests
{
    private static readonly Guid CSharp = Guid.NewGuid();
    private static readonly Guid Sql = Guid.NewGuid();
    private static readonly Guid React = Guid.NewGuid();

    private readonly Memoria _m = new();
    private readonly Guid _candidato = Guid.NewGuid();
    private readonly ServicioAlertas _alertas;

    public ServicioAlertasTests()
    {
        _alertas = new(_m, _m, _m, _m);
        _m.Candidatos[_candidato] = new CandidatoLocal(_candidato, true, true,
        [
            new HabilidadCandidato(CSharp, NivelHabilidad.Avanzado),
            new HabilidadCandidato(Sql, NivelHabilidad.Basico)
        ]);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private VacanteParaAlerta Vacante(string titulo, int diasAntes = 0, DateTimeOffset? expira = null, params HabilidadVacante[] habilidades)
    {
        var v = new VacanteParaAlerta(Guid.NewGuid(), titulo, "Empresa", 18000, 24000, "Bruto", expira,
            _m.Ahora.AddDays(-diasAntes), habilidades);
        _m.Abiertas.Add(v);
        return v;
    }

    private static HabilidadVacante Req(Guid id, NivelHabilidad n = NivelHabilidad.Basico) => new(id, n, true);

    [Fact]
    public async Task OrdenaPorCoincidencia_YNoPasaDeTres()
    {
        var media = Vacante("Media", 0, null, Req(CSharp), Req(React));
        var total = Vacante("Total", 0, null, Req(CSharp), Req(Sql));
        Vacante("Otra media 1", 1, null, Req(Sql), Req(React));
        Vacante("Otra media 2", 2, null, Req(CSharp), Req(React));

        var r = await _alertas.SugerirAsync(_candidato, [], 5, Ct);

        Assert.Equal(3, r.Count);
        Assert.Equal(total.VacanteId, r[0].VacanteId);
        Assert.Equal(100m, r[0].CoincidenciaPct);
        Assert.Equal(media.VacanteId, r[1].VacanteId); // empate en 50 %: la más reciente primero
    }

    [Fact]
    public async Task NoRepiteLasYaEnviadas_NiAQueYaSePostulo()
    {
        var enviada = Vacante("Enviada", 0, null, Req(CSharp));
        var postulada = Vacante("Postulada", 0, null, Req(CSharp));
        var nueva = Vacante("Nueva", 0, null, Req(CSharp));
        _m.Postulaciones.Add(Postulacion.Crear(
            Guid.NewGuid(), "F-1", _candidato, postulada.VacanteId, new ResultadoCoincidencia(100m, 1, 1, 0), true, _m.Ahora));

        var r = await _alertas.SugerirAsync(_candidato, [enviada.VacanteId], 3, Ct);

        Assert.Equal([nueva.VacanteId], r.Select(x => x.VacanteId));
    }

    [Fact]
    public async Task DescartaIncompatiblesYCaducadas()
    {
        Vacante("Sin nada en común", 0, null, Req(React));
        Vacante("Caducada", 0, _m.Ahora.AddMinutes(-1), Req(CSharp));
        var vigente = Vacante("Vigente", 0, _m.Ahora.AddDays(5), Req(CSharp));

        var r = await _alertas.SugerirAsync(_candidato, [], 3, Ct);

        Assert.Equal([vigente.VacanteId], r.Select(x => x.VacanteId));
    }

    [Fact]
    public async Task NivelInsuficiente_NoCuentaComoCompatible()
    {
        Vacante("Pide SQL avanzado", 0, null, Req(Sql, NivelHabilidad.Avanzado));

        Assert.Empty(await _alertas.SugerirAsync(_candidato, [], 3, Ct));
    }

    [Fact]
    public async Task CandidatoSinReplicaOSinHabilidades_NoRecibeNada()
    {
        Vacante("Cualquiera", 0, null, Req(CSharp));
        var sinHabilidades = Guid.NewGuid();
        _m.Candidatos[sinHabilidades] = new CandidatoLocal(sinHabilidades, true, true, []);

        Assert.Empty(await _alertas.SugerirAsync(Guid.NewGuid(), [], 3, Ct));
        Assert.Empty(await _alertas.SugerirAsync(sinHabilidades, [], 3, Ct));
    }
}
