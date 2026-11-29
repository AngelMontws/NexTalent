namespace NexTalent.Vacantes.Domain;

public sealed record FiltroHabilidadItem(Guid HabilidadId, byte? NivelMinimo);

/// <summary>
/// HU-04.01 y HU-04.02: validacion y normalizacion de filtros de busqueda de vacantes.
/// </summary>
public static class ReglasBusquedaVacantes
{
    public const int TamanoPaginaPorDefecto = 20;
    public const int TamanoPaginaMaximo = 50;
    public const int MaximoHabilidadesFiltro = 15;

    public static readonly string[] ModalidadesValidas = ["Presencial", "Hibrido", "Remoto"];

    public static bool EsSalarioMinimoValido(decimal? salarioMin) =>
        salarioMin is null || salarioMin > 0m;

    public static bool TryNormalizarModalidad(string? modalidad, out string? canonica)
    {
        if (string.IsNullOrWhiteSpace(modalidad))
        {
            canonica = null;
            return true;
        }

        var limpia = modalidad.Trim();
        canonica = ModalidadesValidas.FirstOrDefault(
            m => string.Equals(m, limpia, StringComparison.OrdinalIgnoreCase));

        return canonica is not null;
    }

    public static bool TryLeerHabilidades(string[]? entrada, out List<FiltroHabilidadItem> filtros)
    {
        filtros = [];
        foreach (var item in entrada ?? [])
        {
            var partes = item.Split(':', 2, StringSplitOptions.TrimEntries);
            if (!Guid.TryParse(partes[0], out var id) || id == Guid.Empty)
            {
                return false;
            }

            byte? nivel = null;
            if (partes.Length == 2)
            {
                if (!byte.TryParse(partes[1], out var n) || n is < 1 or > 3)
                {
                    return false;
                }

                nivel = n;
            }

            filtros.Add(new FiltroHabilidadItem(id, nivel));
        }

        return filtros.Count <= MaximoHabilidadesFiltro;
    }

    public static int NormalizarPagina(int pagina) => Math.Max(1, pagina);

    public static int NormalizarTamanoPagina(int tamanoPagina) =>
        Math.Clamp(tamanoPagina, 1, TamanoPaginaMaximo);
}