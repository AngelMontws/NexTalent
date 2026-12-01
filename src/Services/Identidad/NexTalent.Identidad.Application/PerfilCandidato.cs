using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NexTalent.Identidad.Application;

public sealed record HabilidadRequest(Guid HabilidadId, JsonElement Nivel);

public sealed record ActualizarPerfilRequest(
    string? Nombres,
    string? ApellidoPaterno,
    string? ApellidoMaterno,
    int? Edad,
    string? Ocupacion,
    string? Ubicacion,
    decimal? SalarioEsperado,
    string? ModalidadPreferida,
    List<HabilidadRequest>? Habilidades,
    DatosSensiblesRequest? Sensibles = null);

/// <summary>
/// CURP y domicilio (opcionales). Si no se manda el objeto, no se cambian; si se manda, se reemplazan todos.
/// Solo los ve el propio candidato.
/// </summary>
public sealed record DatosSensiblesRequest(
    string? Curp, string? Calle, string? NumeroExterior, string? Colonia,
    string? MunicipioAlcaldia, string? EstadoMx, string? CodigoPostal);

public sealed record HabilidadPerfilDto(Guid HabilidadId, byte Nivel, string NivelNombre);

public sealed record DatosSensiblesDto(
    string? Curp, string? Calle, string? NumeroExterior, string? Colonia,
    string? MunicipioAlcaldia, string? EstadoMx, string? CodigoPostal);

public sealed record PerfilCandidatoDto(
    Guid CandidatoId,
    string Nombres,
    string ApellidoPaterno,
    string? ApellidoMaterno,
    byte? Edad,
    string? Ocupacion,
    string? Ubicacion,
    decimal? SalarioEsperado,
    string? ModalidadPreferida,
    byte CompletitudPct,
    long Version,
    IReadOnlyList<HabilidadPerfilDto> Habilidades,
    DatosSensiblesDto? Sensibles,
    bool TieneCv = false,
    bool EmailVerificado = true);

public interface IServicioPerfil
{
    Task<PerfilCandidatoDto> ActualizarAsync(Guid usuarioId, ActualizarPerfilRequest solicitud, CancellationToken ct);
    Task<PerfilCandidatoDto> ObtenerAsync(Guid candidatoId, bool incluirSensibles, CancellationToken ct);
}

public sealed class PerfilInvalidoException(IDictionary<string, string[]> errores)
    : Exception("Perfil no valido.")
{
    public IDictionary<string, string[]> Errores { get; } = errores;
}

public sealed class PerfilNoEncontradoException() : Exception("Perfil no encontrado.");

public sealed class PerfilConflictoException()
    : Exception("El perfil cambio mientras lo editabas. Vuelve a cargarlo.");

public sealed class MensajeriaNoDisponibleException()
    : Exception("El bus de eventos no esta configurado.");

public sealed record HabilidadNormalizada(Guid HabilidadId, byte Nivel);

public sealed record DatosPerfil(
    string Nombres,
    string ApellidoPaterno,
    string? ApellidoMaterno,
    byte? Edad,
    string? Ocupacion,
    string? Ubicacion,
    decimal? SalarioEsperado,
    string? Modalidad,
    IReadOnlyList<HabilidadNormalizada> Habilidades,
    DatosSensiblesRequest? Sensibles = null);

public sealed record ResultadoValidacion(IDictionary<string, string[]> Errores, DatosPerfil? Datos);

public static class ValidadorPerfil
{
    public const int MaximoHabilidades = 20;
    private const decimal SalarioMaximo = 9_999_999_999.99m;
    private static readonly string[] Modalidades = ["Presencial", "Hibrido", "Remoto"];
    private static readonly Regex FormatoCurp = new(@"^[A-Z]{4}\d{6}[HM][A-Z]{5}[A-Z\d]\d$", RegexOptions.CultureInvariant);
    private static readonly Regex FormatoCodigoPostal = new(@"^\d{5}$", RegexOptions.CultureInvariant);

    public static ResultadoValidacion Validar(ActualizarPerfilRequest r)
    {
        var errores = new Dictionary<string, List<string>>();

        void Error(string campo, string mensaje)
        {
            if (!errores.TryGetValue(campo, out var lista))
            {
                lista = new List<string>();
                errores[campo] = lista;
            }

            lista.Add(mensaje);
        }

        string? Texto(string campo, string? valor, int max, bool obligatorio)
        {
            var t = valor?.Trim();
            if (string.IsNullOrEmpty(t))
            {
                if (obligatorio)
                {
                    Error(campo, "Es obligatorio.");
                }

                return null;
            }

            if (t.Length > max)
            {
                Error(campo, $"Maximo {max} caracteres.");
            }

            return t;
        }

        var nombres = Texto("nombres", r.Nombres, 100, true);
        var paterno = Texto("apellidoPaterno", r.ApellidoPaterno, 80, true);
        var materno = Texto("apellidoMaterno", r.ApellidoMaterno, 80, false);
        var ocupacion = Texto("ocupacion", r.Ocupacion, 120, false);
        var ubicacion = Texto("ubicacion", r.Ubicacion, 120, false);

        byte? edad = null;
        if (r.Edad is { } e)
        {
            if (e is < 18 or > 99)
            {
                Error("edad", "La edad debe estar entre 18 y 99 años.");
            }
            else
            {
                edad = (byte)e;
            }
        }

        if (r.SalarioEsperado is { } s && (s <= 0 || s > SalarioMaximo))
        {
            Error("salarioEsperado", "Debe ser mayor a 0 (MXN mensuales).");
        }

        string? modalidad = null;
        if (!string.IsNullOrWhiteSpace(r.ModalidadPreferida))
        {
            modalidad = Modalidades.FirstOrDefault(m => Plano(m) == Plano(r.ModalidadPreferida));
            if (modalidad is null)
            {
                Error("modalidadPreferida", "Valores validos: Presencial, Hibrido, Remoto.");
            }
        }

        var habilidades = new List<HabilidadNormalizada>();
        if (r.Habilidades is null)
        {
            Error("habilidades", "Es obligatorio (puede ser una lista vacia).");
        }
        else
        {
            if (r.Habilidades.Count > MaximoHabilidades)
            {
                Error("habilidades", $"Maximo {MaximoHabilidades} habilidades.");
            }

            var vistas = new HashSet<Guid>();
            for (var i = 0; i < r.Habilidades.Count; i++)
            {
                var h = r.Habilidades[i];
                if (h is null || h.HabilidadId == Guid.Empty)
                {
                    Error($"habilidades[{i}].habilidadId", "Es obligatorio.");
                    continue;
                }

                if (!vistas.Add(h.HabilidadId))
                {
                    Error($"habilidades[{i}].habilidadId", "Habilidad repetida.");
                }

                if (ParsearNivel(h.Nivel) is not { } nivel)
                {
                    Error($"habilidades[{i}].nivel", "Use 1, 2, 3 o Basico, Intermedio, Avanzado.");
                    continue;
                }

                habilidades.Add(new HabilidadNormalizada(h.HabilidadId, nivel));
            }
        }

        DatosSensiblesRequest? sensibles = null;
        if (r.Sensibles is { } d)
        {
            var curp = Texto("curp", d.Curp, 18, false)?.ToUpperInvariant();
            if (curp is not null && !FormatoCurp.IsMatch(curp))
            {
                Error("curp", "La CURP debe tener 18 caracteres con el formato oficial.");
            }

            var cp = Texto("codigoPostal", d.CodigoPostal, 5, false);
            if (cp is not null && !FormatoCodigoPostal.IsMatch(cp))
            {
                Error("codigoPostal", "El codigo postal debe tener 5 digitos.");
            }

            sensibles = new DatosSensiblesRequest(
                curp,
                Texto("calle", d.Calle, 120, false),
                Texto("numeroExterior", d.NumeroExterior, 20, false),
                Texto("colonia", d.Colonia, 100, false),
                Texto("municipioAlcaldia", d.MunicipioAlcaldia, 100, false),
                Texto("estadoMx", d.EstadoMx, 60, false),
                cp);
        }

        var dict = errores.ToDictionary(k => k.Key, v => v.Value.ToArray());
        return new ResultadoValidacion(
            dict,
            dict.Count > 0
                ? null
                : new DatosPerfil(nombres!, paterno!, materno, edad, ocupacion, ubicacion,
                    r.SalarioEsperado, modalidad, habilidades, sensibles));
    }

    public static byte? ParsearNivel(JsonElement valor)
    {
        switch (valor.ValueKind)
        {
            case JsonValueKind.Number:
                return valor.TryGetInt32(out var n) && n is >= 1 and <= 3 ? (byte)n : null;
            case JsonValueKind.String:
                return Plano(valor.GetString()) switch
                {
                    "1" or "basico" => 1,
                    "2" or "intermedio" => 2,
                    "3" or "avanzado" => 3,
                    _ => null
                };
            default:
                return null;
        }
    }

    private static string Plano(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return "";
        }

        var sb = new StringBuilder();
        foreach (var c in texto.Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        return sb.ToString();
    }
}