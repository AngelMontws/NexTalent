using NexTalent.Postulaciones.Domain;

namespace NexTalent.Postulaciones.Application;

/// <summary>Vacante abierta con lo que necesita una alerta (HU-07.02): puesto, empresa y rango salarial.</summary>
public sealed record VacanteParaAlerta(
    Guid VacanteId,
    string Titulo,
    string NombreEmpresa,
    decimal? SalarioMin,
    decimal? SalarioMax,
    string? TipoSalario,
    DateTimeOffset? ExpiraEn,
    DateTimeOffset ActualizadaEn,
    IReadOnlyCollection<HabilidadVacante> Habilidades);

/// <summary>Copia local de las vacantes abiertas (alimentada por VacantePublicada / VacanteCerrada).</summary>
public interface IVacantesAbiertas
{
    Task<IReadOnlyList<VacanteParaAlerta>> ListarAsync(CancellationToken ct);
}

public sealed record VacanteSugerida(
    Guid VacanteId,
    string Titulo,
    string NombreEmpresa,
    decimal? SalarioMin,
    decimal? SalarioMax,
    string? TipoSalario,
    decimal CoincidenciaPct);

/// <summary>
/// HU-07.02: elige hasta 3 vacantes compatibles para la alerta de WhatsApp (P-01) que arma Notificaciones.
/// Solo abiertas y vigentes, con al menos una requerida cumplida, sin las que ya se le enviaron ni a las que ya se postuló.
/// </summary>
public sealed class ServicioAlertas(
    IVacantesAbiertas vacantes,
    IReplicas replicas,
    IPostulacionRepositorio postulaciones,
    TimeProvider reloj)
{
    public const int MaximoPorAlerta = 3;

    public async Task<IReadOnlyList<VacanteSugerida>> SugerirAsync(
        Guid candidatoId, IReadOnlyCollection<Guid> yaEnviadas, int maximo, CancellationToken ct)
    {
        if (await replicas.ObtenerCandidatoAsync(candidatoId, ct) is not { } candidato || candidato.Habilidades.Count == 0)
        {
            return [];
        }

        var ahora = reloj.GetUtcNow();
        var descartadas = new HashSet<Guid>(yaEnviadas);
        foreach (var p in await postulaciones.ListarPorCandidatoAsync(candidatoId, ct))
        {
            descartadas.Add(p.VacanteId);
        }

        var tope = Math.Clamp(maximo, 1, MaximoPorAlerta);
        return [.. (await vacantes.ListarAsync(ct))
            .Where(v => !descartadas.Contains(v.VacanteId)
                && (v.ExpiraEn is null || v.ExpiraEn > ahora)
                && v.Habilidades.Any(h => h.Requerida))
            .Select(v => (Vacante: v, Coincidencia: CalculadoraCoincidencia.Calcular(candidato.Habilidades, v.Habilidades)))
            .Where(x => x.Coincidencia.RequeridasCumplidas > 0)
            .OrderByDescending(x => x.Coincidencia.Porcentaje)
            .ThenByDescending(x => x.Coincidencia.DeseablesCumplidas)
            .ThenByDescending(x => x.Vacante.ActualizadaEn)
            .Take(tope)
            .Select(x => new VacanteSugerida(
                x.Vacante.VacanteId, x.Vacante.Titulo, x.Vacante.NombreEmpresa,
                x.Vacante.SalarioMin, x.Vacante.SalarioMax, x.Vacante.TipoSalario, x.Coincidencia.Porcentaje))];
    }
}
