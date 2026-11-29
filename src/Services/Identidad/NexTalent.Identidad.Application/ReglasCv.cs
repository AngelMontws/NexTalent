namespace NexTalent.Identidad.Application;

/// <summary>HU-02.02 criterio 4: el CV es PDF de máximo 2 MB; si no, se rechaza con el motivo.</summary>
public static class ReglasCv
{
    public const long TamanoMaximo = 2 * 1024 * 1024;
    public const string TipoContenido = "application/pdf";

    /// <summary>Todo PDF empieza con "%PDF-": no basta con la extensión ni con el tipo que manda el navegador.</summary>
    private static ReadOnlySpan<byte> FirmaPdf => "%PDF-"u8;

    public static string? Validar(long tamano, ReadOnlySpan<byte> inicio)
    {
        if (tamano <= 0)
        {
            return "El archivo está vacío.";
        }

        if (tamano > TamanoMaximo)
        {
            return "El CV pesa más de 2 MB. Reduce su tamaño e inténtalo otra vez.";
        }

        return inicio.StartsWith(FirmaPdf) ? null : "Solo se aceptan archivos PDF.";
    }
}
