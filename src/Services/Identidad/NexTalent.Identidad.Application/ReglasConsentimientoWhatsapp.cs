namespace NexTalent.Identidad.Application;

public sealed record CambioConsentimientoWhatsapp(
    string? TelefonoWhatsapp,
    bool OptIn,
    DateTime? OptInFechaUtc,
    long Version);

/// <summary>
/// Reglas para aplicar ConsentimientoWhatsappCambiado en Identidad:
/// descarta versiones viejas o repetidas y garantiza CK_Usuario_OptIn_Fecha.
/// </summary>
public static class ReglasConsentimientoWhatsapp
{
    public const int LongitudMaximaTelefono = 16;

    public static CambioConsentimientoWhatsapp? Evaluar(
        long versionActual,
        long versionEvento,
        string? telefonoWhatsapp,
        bool optIn,
        DateTimeOffset? optInFecha,
        DateTimeOffset ocurridoEn)
    {
        if (versionEvento <= versionActual)
        {
            return null;
        }

        var telefono = NormalizarTelefono(telefonoWhatsapp);
        var fecha = optIn
            ? (optInFecha ?? ocurridoEn).UtcDateTime
            : optInFecha?.UtcDateTime;

        return new CambioConsentimientoWhatsapp(telefono, optIn, fecha, versionEvento);
    }

    private static string? NormalizarTelefono(string? telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono))
        {
            return null;
        }

        var limpio = telefono.Trim();
        return limpio.Length <= LongitudMaximaTelefono
            ? limpio
            : limpio[..LongitudMaximaTelefono];
    }
}