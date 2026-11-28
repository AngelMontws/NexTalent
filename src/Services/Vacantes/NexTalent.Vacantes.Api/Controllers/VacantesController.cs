using System.Security.Claims;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Vacantes.Infrastructure.Persistence;
using NexTalent.Vacantes.Infrastructure.Persistence.Entities;

namespace NexTalent.Vacantes.Api.Controllers;

public sealed record HabilidadSolicitud(Guid HabilidadId, byte Nivel, bool EsRequerida);

public sealed record CrearVacanteSolicitud(
    string? Titulo,
    string? Descripcion,
    string? Actividades,
    string? Beneficios,
    decimal? SalarioMin,
    decimal? SalarioMax,
    string? TipoSalario,
    string? Modalidad,
    string? Jornada,
    string? Ubicacion,
    List<HabilidadSolicitud>? Habilidades);

public sealed record HabilidadVacanteDto(Guid HabilidadId, string Nombre, string Nivel, bool EsRequerida);

public sealed record VacanteDto(
    Guid Id,
    Guid EmpresaId,
    string NombreEmpresa,
    Guid ReclutadorId,
    string Titulo,
    string Descripcion,
    string? Actividades,
    string? Beneficios,
    decimal SalarioMin,
    decimal SalarioMax,
    string TipoSalario,
    string Modalidad,
    string Jornada,
    string Ubicacion,
    string Estado,
    DateTimeOffset? PublicadaEn,
    DateTimeOffset? ExpiraEn,
    IReadOnlyList<HabilidadVacanteDto> Habilidades);

/// <summary>Por el gateway: /api/vacantes/**.</summary>
[ApiController]
[Route("vacantes")]
public sealed class VacantesController(
    VacantesDbContext db, TimeProvider reloj, IServiceProvider servicios) : ControllerBase
{
    private const int MaxHabilidades = 15;
    private const int VigenciaDias = 30;

    private static readonly string[] Modalidades = ["Presencial", "Hibrido", "Remoto"];
    private static readonly string[] TiposSalario = [Contracts.TiposSalario.Bruto, Contracts.TiposSalario.Neto];

    /// <summary>RN-02, HU-03.01 y HU-03.02. Publica la vacante y emite VacantePublicada por Outbox.</summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Crear(CrearVacanteSolicitud s, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var reclutadorId) || reclutadorId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (!string.Equals(User.FindFirstValue("role"), "Reclutador", StringComparison.OrdinalIgnoreCase)
            || !Guid.TryParse(User.FindFirstValue("empresa_id"), out var empresaId) || empresaId == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        var errores = Validar(s, out var modalidad, out var tipoSalario);
        if (errores.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(
                errores.ToDictionary(e => e.Key, e => e.Value.ToArray())));
        }

        if (servicios.GetService<IPublishEndpoint>() is not { } bus)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Mensajeria no configurada.");
        }

        var empresa = await db.Empresas.FirstOrDefaultAsync(e => e.EmpresaId == empresaId, ct);
        if (empresa is not { Verificada: true })
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "Tu empresa aun no esta verificada: no puedes publicar.");
        }

        var solicitadas = s.Habilidades!;
        var ids = solicitadas.Select(h => h.HabilidadId).ToList();
        var catalogo = await db.Habilidades.AsNoTracking()
            .Where(h => ids.Contains(h.Id) && h.EstadoAprobacion == "Aprobada")
            .ToDictionaryAsync(h => h.Id, h => h.Nombre, ct);
        if (catalogo.Count != ids.Count)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["habilidades"] =
                [
                    "Hay habilidades que no existen o no estan aprobadas: "
                    + string.Join(", ", ids.Where(i => !catalogo.ContainsKey(i)))
                ]
            }));
        }

        var ahora = reloj.GetUtcNow();
        ahora = new DateTimeOffset(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
        var expira = ahora.AddDays(VigenciaDias);

        var vacante = new Vacante
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = empresaId,
            ReclutadorId = reclutadorId,
            Titulo = s.Titulo!.Trim(),
            Descripcion = s.Descripcion!.Trim(),
            Actividades = Limpio(s.Actividades),
            Beneficios = Limpio(s.Beneficios),
            SalarioMin = s.SalarioMin!.Value,
            SalarioMax = s.SalarioMax!.Value,
            TipoSalario = tipoSalario,
            Modalidad = modalidad,
            Jornada = s.Jornada!.Trim(),
            Ubicacion = s.Ubicacion!.Trim(),
            Estado = "Publicada",
            PublicadaEn = ahora.UtcDateTime,
            ExpiraEn = expira.UtcDateTime,
            Recordatorio27dEnviado = false,
            VersionEvento = 1,
            CreadaEn = ahora.UtcDateTime,
            Habilidades = [.. solicitadas.Select(h => new VacanteHabilidad
            {
                HabilidadId = h.HabilidadId,
                Nivel = h.Nivel,
                EsRequerida = h.EsRequerida
            })]
        };
        db.Vacantes.Add(vacante);

        await bus.Publish(new VacantePublicada(
            Guid.CreateVersion7(),
            ahora,
            vacante.Id,
            empresaId,
            empresa.Nombre,
            vacante.Titulo,
            reclutadorId,
            vacante.SalarioMin,
            vacante.SalarioMax,
            vacante.TipoSalario,
            ahora,
            expira,
            [.. solicitadas.Select(h => new HabilidadDeVacante(h.HabilidadId, NombreNivel(h.Nivel), h.EsRequerida))],
            vacante.VersionEvento), ct);

        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Detalle), new { id = vacante.Id }, Mapear(vacante, empresa.Nombre, catalogo));
    }

    /// <summary>Solo vacantes publicadas; cualquier otro estado responde 404.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> Detalle(Guid id, CancellationToken ct)
    {
        var v = await db.Vacantes.AsNoTracking()
            .Include(x => x.Empresa)
            .Include(x => x.Habilidades).ThenInclude(h => h.Habilidad)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id && x.Estado == "Publicada", ct);

        return v is null
            ? NotFound()
            : Ok(Mapear(v, v.Empresa.Nombre, v.Habilidades.ToDictionary(h => h.HabilidadId, h => h.Habilidad.Nombre)));
    }

    private static Dictionary<string, List<string>> Validar(
        CrearVacanteSolicitud s, out string modalidad, out string tipoSalario)
    {
        var e = new Dictionary<string, List<string>>();
        void Error(string campo, string mensaje) =>
            (e.TryGetValue(campo, out var l) ? l : e[campo] = []).Add(mensaje);

        modalidad = "";
        tipoSalario = "";

        if (string.IsNullOrWhiteSpace(s.Titulo)) Error("titulo", "El titulo es obligatorio.");
        else if (s.Titulo.Trim().Length > 150) Error("titulo", "El titulo admite hasta 150 caracteres.");

        if (string.IsNullOrWhiteSpace(s.Descripcion)) Error("descripcion", "La descripcion es obligatoria.");

        if (s.Actividades?.Trim().Length > 2000) Error("actividades", "Admite hasta 2000 caracteres.");
        if (s.Beneficios?.Trim().Length > 2000) Error("beneficios", "Admite hasta 2000 caracteres.");

        if (s.SalarioMin is null || s.SalarioMin <= 0) Error("salarioMin", "El salario minimo es obligatorio y mayor a 0.");
        if (s.SalarioMax is null) Error("salarioMax", "El salario maximo es obligatorio.");
        else if (s.SalarioMin is not null && s.SalarioMax < s.SalarioMin)
            Error("salarioMax", "El maximo debe ser igual o mayor al minimo.");
        if (s.SalarioMin > 9_999_999_999m || s.SalarioMax > 9_999_999_999m)
            Error("salarioMax", "El monto excede el limite permitido.");

        var tipo = TiposSalario.FirstOrDefault(t => string.Equals(t, s.TipoSalario?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (tipo is null) Error("tipoSalario", "Indica Bruto o Neto.");
        else tipoSalario = tipo;

        var mod = Modalidades.FirstOrDefault(m => string.Equals(m, s.Modalidad?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (mod is null) Error("modalidad", "Indica Presencial, Hibrido o Remoto.");
        else modalidad = mod;

        if (string.IsNullOrWhiteSpace(s.Jornada)) Error("jornada", "La jornada es obligatoria.");
        else if (s.Jornada.Trim().Length > 30) Error("jornada", "La jornada admite hasta 30 caracteres.");

        if (string.IsNullOrWhiteSpace(s.Ubicacion)) Error("ubicacion", "La ubicacion es obligatoria.");
        else if (s.Ubicacion.Trim().Length > 120) Error("ubicacion", "La ubicacion admite hasta 120 caracteres.");

        var hs = s.Habilidades;
        if (hs is null || hs.Count == 0) Error("habilidades", "Agrega al menos 1 habilidad requerida.");
        else
        {
            if (hs.Count > MaxHabilidades) Error("habilidades", $"Maximo {MaxHabilidades} habilidades.");
            if (!hs.Any(h => h.EsRequerida)) Error("habilidades", "Agrega al menos 1 habilidad requerida.");
            if (hs.Any(h => h.HabilidadId == Guid.Empty)) Error("habilidades", "Hay una habilidad sin identificador.");
            if (hs.Select(h => h.HabilidadId).Distinct().Count() != hs.Count) Error("habilidades", "Hay habilidades repetidas.");
            if (hs.Any(h => h.Nivel is < 1 or > 3)) Error("habilidades", "El nivel debe ser 1, 2 o 3.");
        }

        return e;
    }

    private static string NombreNivel(byte nivel) => nivel switch
    {
        1 => Niveles.Basico,
        2 => Niveles.Intermedio,
        3 => Niveles.Avanzado,
        _ => throw new ArgumentOutOfRangeException(nameof(nivel))
    };

    private static string? Limpio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static VacanteDto Mapear(Vacante v, string nombreEmpresa, IReadOnlyDictionary<Guid, string> nombres) => new(
        v.Id, v.EmpresaId, nombreEmpresa, v.ReclutadorId, v.Titulo, v.Descripcion, v.Actividades, v.Beneficios,
        v.SalarioMin, v.SalarioMax, v.TipoSalario, v.Modalidad, v.Jornada, v.Ubicacion, v.Estado,
        v.PublicadaEn is { } p ? new DateTimeOffset(DateTime.SpecifyKind(p, DateTimeKind.Utc)) : null,
        v.ExpiraEn is { } x ? new DateTimeOffset(DateTime.SpecifyKind(x, DateTimeKind.Utc)) : null,
        [.. v.Habilidades.Select(h => new HabilidadVacanteDto(
            h.HabilidadId, nombres.GetValueOrDefault(h.HabilidadId, ""), NombreNivel(h.Nivel), h.EsRequerida))]);
}