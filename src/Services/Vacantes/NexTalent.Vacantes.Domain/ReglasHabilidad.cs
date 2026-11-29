using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace NexTalent.Vacantes.Domain;

/// <summary>
/// HU-02.01 (criterio 4): reglas para proponer una habilidad que no está en el catálogo.
/// La propuesta queda "Pendiente" hasta que un administrador la apruebe o la rechace.
/// </summary>
public static partial class ReglasHabilidad
{
    public const int LongitudMinima = 2;
    public const int LongitudMaxima = 80;
    public const int CategoriaMaxima = 60;
    public const string CategoriaPorDefecto = "Otras";

    public const string Aprobada = "Aprobada";
    public const string Pendiente = "Pendiente";
    public const string Rechazada = "Rechazada";

    /// <summary>Quita espacios de más: "  power   bi " → "power bi".</summary>
    public static string Normalizar(string? texto) => EspaciosRepetidos().Replace(texto?.Trim() ?? "", " ");

    /// <summary>Devuelve el motivo si el nombre no sirve, o null si es válido.</summary>
    public static string? Validar(string nombreNormalizado)
    {
        if (nombreNormalizado.Length < LongitudMinima)
        {
            return $"Escribe al menos {LongitudMinima} caracteres.";
        }

        if (nombreNormalizado.Length > LongitudMaxima)
        {
            return $"Máximo {LongitudMaxima} caracteres.";
        }

        return CaracteresPermitidos().IsMatch(nombreNormalizado)
            ? null
            : "Usa solo letras, números, espacios y . + # / - ( ).";
    }

    /// <summary>Categoría limpia; si no se manda, "Otras".</summary>
    public static string Categoria(string? categoria)
    {
        var c = Normalizar(categoria);
        return c.Length == 0 ? CategoriaPorDefecto : c[..Math.Min(c.Length, CategoriaMaxima)];
    }

    /// <summary>
    /// Clave para detectar repetidas sin importar mayúsculas, acentos ni espacios:
    /// "Atención a Clientes" y "atencion a  clientes" son la misma habilidad.
    /// </summary>
    public static string Clave(string? nombre)
    {
        var descompuesto = Normalizar(nombre).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);
        foreach (var c in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex EspaciosRepetidos();

    [GeneratedRegex(@"^[\p{L}\p{N} .+#/()\-]+$")]
    private static partial Regex CaracteresPermitidos();
}
