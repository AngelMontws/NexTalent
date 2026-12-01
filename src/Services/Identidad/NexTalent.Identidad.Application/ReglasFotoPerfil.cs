namespace NexTalent.Identidad.Application;

/// <summary>
/// Foto de perfil del candidato o reclutador: JPG, PNG o WebP de máximo 100 KB.
/// El navegador la recorta a 256 px antes de subirla; aquí se revisa el contenido real (firma), no la extensión.
/// </summary>
public static class ReglasFotoPerfil
{
    public const int TamanoMaximo = 100 * 1024;

    /// <summary>Devuelve el tipo de contenido si la imagen es válida; si no, el motivo del rechazo.</summary>
    public static (string? Tipo, string? Motivo) Validar(ReadOnlySpan<byte> contenido)
    {
        if (contenido.IsEmpty)
        {
            return (null, "La imagen está vacía.");
        }

        if (contenido.Length > TamanoMaximo)
        {
            return (null, "La foto pesa más de 100 KB. Elige una imagen más ligera.");
        }

        return DetectarTipo(contenido) is { } tipo
            ? (tipo, null)
            : (null, "Solo se aceptan imágenes JPG, PNG o WebP.");
    }

    private static string? DetectarTipo(ReadOnlySpan<byte> c)
    {
        if (c.Length >= 3 && c[0] == 0xFF && c[1] == 0xD8 && c[2] == 0xFF)
        {
            return "image/jpeg";
        }

        if (c.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return "image/png";
        }

        if (c.Length >= 12 && c[..4].SequenceEqual("RIFF"u8) && c[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }
}
