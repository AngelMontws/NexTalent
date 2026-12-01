using System.Globalization;
using System.Text.RegularExpressions;

namespace NexTalent.Identidad.Application;

public enum ResultadoAprobacionReclutador
{
    Aprobado,
    NoEncontrado,
    YaAprobado,
    EmpresaNoAprobada,
    SinPermiso
}

/// <summary>
/// HU-01.02 y HU-08.01: reglas del registro de empresa, verificación por el administrador
/// y aprobación de reclutadores adicionales vinculados por RFC.
/// RFC de persona moral (12) o física (13): letras, fecha AAMMDD válida y homoclave de 3.
/// </summary>
public static partial class ReglasEmpresa
{
    public const string Pendiente = "Pendiente";
    public const string Aprobada = "Aprobada";
    public const string Rechazada = "Rechazada";

    public const int NombreMaximo = 160;
    public const int NombreContactoMaximo = 120;
    public const int SitioWebMaximo = 300;
    public const int MotivoMinimo = 5;
    public const int MotivoMaximo = 500;

    /// <summary>Valida el enlace https:// opcional de la empresa (REC-20). Devuelve null si es válido o vacío.</summary>
    public static string? ValidarSitioWeb(string? sitioWeb)
    {
        var texto = sitioWeb?.Trim();
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        if (texto.Length > SitioWebMaximo)
        {
            return $"La página web admite hasta {SitioWebMaximo} caracteres.";
        }

        return Uri.TryCreate(texto, UriKind.Absolute, out var uri)
            && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && uri.Host.Contains('.', StringComparison.Ordinal)
            ? null
            : "Escribe la página web completa de la empresa, empezando por https://";
    }

    public static string NormalizarRfc(string? rfc) => (rfc ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");

    /// <summary>null si el RFC es válido; si no, el formato esperado.</summary>
    public static string? ValidarRfc(string rfcNormalizado)
    {
        var m = FormatoRfc().Match(rfcNormalizado);
        if (!m.Success)
        {
            return "El RFC debe tener 12 caracteres (persona moral, ej. ABC010203XY1) o 13 (persona física, ej. ABCD010203XY1).";
        }

        return DateTime.TryParseExact(m.Groups["fecha"].Value, "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? null
            : "La fecha del RFC (AAMMDD) no es válida.";
    }

    /// <summary>HU-08.01 c2: aprobar o rechazar exige motivo (la bitácora lo guarda y no se puede editar).</summary>
    public static string? ValidarMotivo(string? motivo)
    {
        var m = (motivo ?? "").Trim();
        return m.Length < MotivoMinimo
            ? $"Escribe el motivo (mínimo {MotivoMinimo} caracteres)."
            : m.Length > MotivoMaximo ? $"El motivo admite hasta {MotivoMaximo} caracteres." : null;
    }

    /// <summary>
    /// HU-01.02 c2: solo se puede aprobar a un reclutador pendiente si la empresa ya fue aprobada.
    /// </summary>
    public static ResultadoAprobacionReclutador EvaluarAprobacionReclutador(
        bool empresaVerificada, string? estadoVerificacion, bool reclutadorYaAprobado)
    {
        if (!empresaVerificada || !string.Equals(estadoVerificacion, Aprobada, StringComparison.Ordinal))
        {
            return ResultadoAprobacionReclutador.EmpresaNoAprobada;
        }

        return reclutadorYaAprobado
            ? ResultadoAprobacionReclutador.YaAprobado
            : ResultadoAprobacionReclutador.Aprobado;
    }

    [GeneratedRegex(@"^[A-ZÑ&]{3,4}(?<fecha>\d{6})[A-Z\d]{3}$")]
    private static partial Regex FormatoRfc();
}