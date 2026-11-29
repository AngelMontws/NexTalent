namespace NexTalent.Identidad.Domain;

/// <summary>
/// HU-02.04: calcula el porcentaje de completitud del perfil del candidato (0 a 100).
/// Ponderacion alineada con ServicioRegistro e IdentidadDbInitializer:
/// - Nombre completo y medio de contacto: 25%
/// - Ocupacion: 15%
/// - Ubicacion: 15%
/// - Salario esperado (> 0): 10%
/// - Modalidad preferida: 10%
/// - Al menos 3 habilidades (minimo para postularse): 25%
/// </summary>
public static class ReglasCompletitudPerfil
{
    public const int HabilidadesMinimas = 3;

    public static byte Calcular(
        bool tieneNombre,
        bool tieneContacto,
        string? ocupacion,
        string? ubicacion,
        decimal? salarioEsperado,
        string? modalidadPreferida,
        int cantidadHabilidades)
    {
        var total = 0;

        if (tieneNombre && tieneContacto)
        {
            total += 25;
        }

        if (!string.IsNullOrWhiteSpace(ocupacion))
        {
            total += 15;
        }

        if (!string.IsNullOrWhiteSpace(ubicacion))
        {
            total += 15;
        }

        if (salarioEsperado is > 0)
        {
            total += 10;
        }

        if (!string.IsNullOrWhiteSpace(modalidadPreferida))
        {
            total += 10;
        }

        if (cantidadHabilidades >= HabilidadesMinimas)
        {
            total += 25;
        }

        return (byte)Math.Clamp(total, 0, 100);
    }
}