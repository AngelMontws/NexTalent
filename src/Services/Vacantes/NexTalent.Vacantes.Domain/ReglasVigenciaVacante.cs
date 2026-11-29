namespace NexTalent.Vacantes.Domain;

/// <summary>
/// HU-03.03 y RN-04: reglas puras de vigencia (30 dias), aviso previo (27 dias / 3 dias antes),
/// renovacion y cierre manual de vacantes.
/// </summary>
public static class ReglasVigenciaVacante
{
    public const int VigenciaDias = 30;
    public const int DiasAvisoPrevio = 3;

    public static bool DebeEnviarRecordatorio(
        string estado,
        bool recordatorioEnviado,
        DateTime? expiraEnUtc,
        DateTime ahoraUtc)
    {
        if (!string.Equals(estado, "Publicada", StringComparison.Ordinal)
            || recordatorioEnviado
            || expiraEnUtc is not { } expira)
        {
            return false;
        }

        return expira > ahoraUtc && expira <= ahoraUtc.AddDays(DiasAvisoPrevio);
    }

    public static bool DebeCaducar(string estado, DateTime? expiraEnUtc, DateTime ahoraUtc) =>
        string.Equals(estado, "Publicada", StringComparison.Ordinal)
        && expiraEnUtc is { } expira
        && expira <= ahoraUtc;

    public static bool PuedeRenovar(string estado) =>
        estado is "Publicada" or "Cerrada" or "Caducada";

    public static bool PuedeCerrar(string estado) =>
        estado is "Publicada" or "OcultaPorReportes";

    public static DateTime CalcularNuevaExpiracion(DateTime? expiraActualUtc, DateTime ahoraUtc)
    {
        var baseFecha = expiraActualUtc is { } exp && exp > ahoraUtc ? exp : ahoraUtc;
        return baseFecha.AddDays(VigenciaDias);
    }
}