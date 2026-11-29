namespace NexTalent.Vacantes.Domain;

public enum EstadoFiltroVacanteModeracion
{
    Todas,
    OcultaPorReportes,
    Publicada,
    Cerrada
}

/// <summary>
/// HU-08.03: reglas puras de moderacion de habilidades propuestas y vacantes reportadas.
/// Alineado con CK_BitacoraModeracion_Motivo (5 a 500 caracteres).
/// </summary>
public static class ReglasModeracion
{
    public const int MotivoMinimo = 5;
    public const int MotivoMaximo = 500;

    public const string EntidadVacante = "Vacante";
    public const string EntidadHabilidad = "Habilidad";

    public const string AccionAprobada = "Aprobada";
    public const string AccionRechazada = "Rechazada";

    public const string MotivoAprobacionHabilidadPorDefecto = "Aprobada por administrador.";
    public const string MotivoAprobacionVacantePorDefecto = "Aprobada tras revision de reportes.";

    public static string? ValidarMotivo(string? motivo)
    {
        var limpio = (motivo ?? "").Trim();
        if (limpio.Length < MotivoMinimo)
        {
            return $"Escribe el motivo (minimo {MotivoMinimo} caracteres).";
        }

        return limpio.Length > MotivoMaximo
            ? $"El motivo admite hasta {MotivoMaximo} caracteres."
            : null;
    }

    public static string? NormalizarEstadoHabilidad(string? estado, out bool valido)
    {
        if (estado is null)
        {
            valido = true;
            return ReglasHabilidad.Pendiente;
        }

        var limpio = estado.Trim();
        if (limpio.Length == 0)
        {
            valido = true;
            return null;
        }

        if (string.Equals(limpio, ReglasHabilidad.Pendiente, StringComparison.OrdinalIgnoreCase))
        {
            valido = true;
            return ReglasHabilidad.Pendiente;
        }

        if (string.Equals(limpio, ReglasHabilidad.Aprobada, StringComparison.OrdinalIgnoreCase))
        {
            valido = true;
            return ReglasHabilidad.Aprobada;
        }

        if (string.Equals(limpio, ReglasHabilidad.Rechazada, StringComparison.OrdinalIgnoreCase))
        {
            valido = true;
            return ReglasHabilidad.Rechazada;
        }

        valido = false;
        return null;
    }

    public static bool TryNormalizarEstadoVacante(string? estado, out EstadoFiltroVacanteModeracion filtro)
    {
        if (estado is null)
        {
            filtro = EstadoFiltroVacanteModeracion.OcultaPorReportes;
            return true;
        }

        var limpio = estado.Trim();
        if (limpio.Length == 0)
        {
            filtro = EstadoFiltroVacanteModeracion.Todas;
            return true;
        }

        if (string.Equals(limpio, "Pendiente", StringComparison.OrdinalIgnoreCase)
            || string.Equals(limpio, ReglasReporteVacante.EstadoOcultaPorReportes, StringComparison.OrdinalIgnoreCase))
        {
            filtro = EstadoFiltroVacanteModeracion.OcultaPorReportes;
            return true;
        }

        if (string.Equals(limpio, ReglasHabilidad.Aprobada, StringComparison.OrdinalIgnoreCase)
            || string.Equals(limpio, ReglasReporteVacante.EstadoPublicada, StringComparison.OrdinalIgnoreCase))
        {
            filtro = EstadoFiltroVacanteModeracion.Publicada;
            return true;
        }

        if (string.Equals(limpio, ReglasHabilidad.Rechazada, StringComparison.OrdinalIgnoreCase)
            || string.Equals(limpio, "Cerrada", StringComparison.OrdinalIgnoreCase))
        {
            filtro = EstadoFiltroVacanteModeracion.Cerrada;
            return true;
        }

        filtro = EstadoFiltroVacanteModeracion.Todas;
        return false;
    }

    public static bool PuedeAprobarVacante(string estadoActual) =>
        string.Equals(estadoActual, ReglasReporteVacante.EstadoOcultaPorReportes, StringComparison.Ordinal);

    public static bool PuedeRechazarVacante(string estadoActual) =>
        string.Equals(estadoActual, ReglasReporteVacante.EstadoOcultaPorReportes, StringComparison.Ordinal)
        || string.Equals(estadoActual, ReglasReporteVacante.EstadoPublicada, StringComparison.Ordinal);
}