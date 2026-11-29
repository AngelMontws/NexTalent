using System.Globalization;
using System.Text;

namespace NexTalent.Notificaciones.Application;

/// <summary>Vacante compatible que propone Postulaciones (POST /interno/postulaciones/sugerencias).</summary>
public sealed record VacanteSugerida(
    Guid VacanteId,
    string Titulo,
    string NombreEmpresa,
    decimal? SalarioMin,
    decimal? SalarioMax,
    string? TipoSalario,
    decimal CoincidenciaPct);

public interface ISugerenciasVacantes
{
    /// <summary>Hasta 3 vacantes compatibles, sin las ya enviadas ni a las que ya se postuló.</summary>
    Task<IReadOnlyList<VacanteSugerida>> SugerirAsync(Guid candidatoId, IReadOnlyCollection<Guid> yaEnviadas, CancellationToken ct);
}

/// <summary>Candidato con WhatsApp vinculado (opt-in) y frecuencia Diaria o Semanal.</summary>
public sealed record DestinatarioAlerta(
    Guid UsuarioId,
    string Telefono,
    string Frecuencia,
    DateTimeOffset? UltimaAlerta,
    IReadOnlyCollection<Guid> YaEnviadas);

/// <summary>IdAlerta: id del mensaje enviado; Meta lo regresa como context.id cuando la persona toca un botón.</summary>
public sealed record AlertaEnviada(
    Guid UsuarioId,
    string IdAlerta,
    IReadOnlyList<(VacanteSugerida Vacante, string Boton)> Botones,
    DateTimeOffset Fecha);

public interface IRegistroAlertas
{
    Task<IReadOnlyList<DestinatarioAlerta>> DestinatariosAsync(Guid? soloUsuario, CancellationToken ct);
    Task RegistrarAsync(AlertaEnviada alerta, CancellationToken ct);
}

/// <summary>
/// HU-07.02 / NT-046 (plantilla P-01): alerta diaria o semanal por WhatsApp con máximo 3 vacantes compatibles,
/// solo texto, con puesto, empresa verificada, rango salarial y un botón «Postularme» por vacante.
/// La respuesta al botón ya la atiende <see cref="ServicioWebhook"/> (HU-07.03).
/// </summary>
public sealed class ServicioAlertasVacantes(
    IRegistroAlertas registro,
    ISugerenciasVacantes sugerencias,
    IWhatsapp whatsapp,
    TimeProvider reloj)
{
    public const string Plantilla = "P-01";
    public const string Diaria = "Diaria";
    public const string Semanal = "Semanal";
    public const string Ninguna = "Ninguna";
    public static readonly string[] Frecuencias = [Diaria, Semanal, Ninguna];

    /// <summary>Hora del centro de México (UTC-6, sin horario de verano desde 2022).</summary>
    private static readonly TimeSpan HoraMexico = TimeSpan.FromHours(-6);

    /// <param name="forzar">Solo para el simulador de la demo: envía aunque hoy ya se haya mandado.</param>
    /// <returns>Cuántas alertas se enviaron.</returns>
    public async Task<int> EnviarAsync(Guid? soloUsuario, bool forzar, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var enviadas = 0;
        foreach (var d in await registro.DestinatariosAsync(soloUsuario, ct))
        {
            if (!forzar && !TocaEnviar(d.Frecuencia, d.UltimaAlerta, ahora))
            {
                continue;
            }

            var vacantes = await sugerencias.SugerirAsync(d.UsuarioId, d.YaEnviadas, ct);
            if (vacantes.Count == 0)
            {
                continue;
            }

            var botones = vacantes.Select((v, i) => (v, Boton(i + 1, vacantes.Count))).ToList();
            var envio = await whatsapp.EnviarPlantillaAsync(d.Telefono, Plantilla, Texto(vacantes), ct);
            if (!envio.Exito || envio.IdExterno is null)
            {
                // No se registra: al día siguiente se vuelve a intentar con las mismas vacantes.
                continue;
            }

            await registro.RegistrarAsync(new AlertaEnviada(d.UsuarioId, envio.IdExterno, botones, ahora), ct);
            enviadas++;
        }

        return enviadas;
    }

    /// <summary>Diaria: una por día (hora de México). Semanal: 7 días o más desde la última.</summary>
    public static bool TocaEnviar(string frecuencia, DateTimeOffset? ultima, DateTimeOffset ahora)
    {
        if (ultima is null)
        {
            return frecuencia is Diaria or Semanal;
        }

        var dias = (ahora.ToOffset(HoraMexico).Date - ultima.Value.ToOffset(HoraMexico).Date).Days;
        return frecuencia switch
        {
            Diaria => dias >= 1,
            Semanal => dias >= 7,
            _ => false
        };
    }

    /// <summary>Si hay una sola vacante el botón es «Postularme»; si hay varias, «Postularme 1», «Postularme 2»…</summary>
    public static string Boton(int numero, int total) => total == 1 ? "Postularme" : $"Postularme {numero}";

    /// <summary>Solo texto (sin imágenes). Nunca pide dinero ni datos bancarios (HU-07.03 c4).</summary>
    public static string Texto(IReadOnlyList<VacanteSugerida> vacantes)
    {
        var mx = CultureInfo.GetCultureInfo("es-MX");
        var sb = new StringBuilder();
        sb.AppendLine(vacantes.Count == 1 ? "NexTalent | Encontramos una vacante para ti:" : $"NexTalent | Encontramos {vacantes.Count} vacantes para ti:");
        for (var i = 0; i < vacantes.Count; i++)
        {
            var v = vacantes[i];
            sb.AppendLine();
            sb.AppendLine($"{i + 1}. {v.Titulo}");
            sb.AppendLine($"   {v.NombreEmpresa} (empresa verificada)");
            var salario = v.SalarioMin is { } min && v.SalarioMax is { } max
                ? $"{min.ToString("C0", mx)} a {max.ToString("C0", mx)} al mes"
                : "Salario visible en la vacante";
            sb.AppendLine($"   {salario}{(string.IsNullOrWhiteSpace(v.TipoSalario) ? "" : $" ({v.TipoSalario.ToLowerInvariant()})")}");
        }

        sb.AppendLine();
        sb.AppendLine(vacantes.Count == 1
            ? "Toca «Postularme» para enviar tu postulación."
            : $"Toca «Postularme» con el número de la vacante (1 a {vacantes.Count}) para enviar tu postulación.");
        sb.Append("NexTalent nunca te pide dinero ni datos bancarios. Responde BAJA para dejar de recibir mensajes.");
        return sb.ToString();
    }
}
