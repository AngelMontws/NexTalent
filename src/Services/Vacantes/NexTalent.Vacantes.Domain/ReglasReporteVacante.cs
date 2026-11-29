namespace NexTalent.Vacantes.Domain;

/// <summary>
/// HU-08.02: reglas puras para reportar vacantes sospechosas y ocultarlas al alcanzar 3 reportes distintos.
/// Ocultar por reportes no cierra la vacante ni publica VacanteCerrada (queda pendiente de moderacion).
/// </summary>
public static class ReglasReporteVacante
{
    public const int UmbralOcultamiento = 3;
    public const int DetalleMaximo = 500;
    public const string EstadoPublicada = "Publicada";
    public const string EstadoOcultaPorReportes = "OcultaPorReportes";

    public static readonly string[] MotivosValidos =
    [
        "PideDinero",
        "VacanteFalsa",
        "Discriminatoria",
        "Otro"
    ];

    public static string? NormalizarMotivo(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return null;
        }

        var limpio = motivo.Trim();
        return MotivosValidos.FirstOrDefault(m => string.Equals(m, limpio, StringComparison.OrdinalIgnoreCase));
    }

    public static string? ValidarDetalle(string? detalle)
    {
        if (string.IsNullOrWhiteSpace(detalle))
        {
            return null;
        }

        return detalle.Trim().Length > DetalleMaximo
            ? $"El detalle admite hasta {DetalleMaximo} caracteres."
            : null;
    }

    public static bool PuedeReportarRol(string? rol) =>
        string.Equals(rol, "Candidato", StringComparison.OrdinalIgnoreCase)
        || string.Equals(rol, "Reclutador", StringComparison.OrdinalIgnoreCase);

    public static bool DebeOcultarPorReportes(string estadoActual, int totalReportes) =>
        string.Equals(estadoActual, EstadoPublicada, StringComparison.Ordinal)
        && totalReportes >= UmbralOcultamiento;
}