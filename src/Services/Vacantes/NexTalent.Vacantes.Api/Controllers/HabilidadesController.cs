using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexTalent.Vacantes.Domain;
using NexTalent.Vacantes.Infrastructure.Persistence;
using NexTalent.Vacantes.Infrastructure.Persistence.Entities;

namespace NexTalent.Vacantes.Api.Controllers;

public sealed record HabilidadDto(Guid Id, string Nombre, string Categoria);

public sealed record PropuestaHabilidadSolicitud(string? Nombre, string? Categoria);

/// <summary>Estado: Pendiente, Aprobada o Rechazada.</summary>
public sealed record PropuestaHabilidadDto(Guid Id, string Nombre, string Categoria, string Estado, Guid? PropuestaPor);

/// <summary>El administrador puede corregir el nombre o la categoría al aprobar y opcionalmente indicar motivo.</summary>
public sealed record AprobarHabilidadSolicitud(string? Nombre, string? Categoria, string? Motivo = null);

/// <summary>HU-08.03 c2: motivo obligatorio al rechazar una habilidad.</summary>
public sealed record RechazarHabilidadSolicitud(string? Motivo);

public sealed record BitacoraModeracionDto(
    Guid Id,
    string EntidadTipo,
    Guid EntidadId,
    Guid AdministradorId,
    string Accion,
    string Motivo,
    DateTime Fecha);

/// <summary>Catálogo normalizado de habilidades (HU-02.01, HU-03.02, HU-08.03). Por el gateway: /api/habilidades.</summary>
[ApiController]
[Route("habilidades")]
public sealed class HabilidadesController(IServiceProvider servicios, TimeProvider reloj) : ControllerBase
{
    private const int Maximo = 100;
    private const int LongitudMinimaTexto = 2;

    /// <summary>Solo habilidades Aprobadas. texto (mínimo 2 letras) y categoria son filtros opcionales.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string? texto, [FromQuery] string? categoria, CancellationToken ct)
    {
        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var consulta = db.Habilidades.AsNoTracking().Where(h => h.EstadoAprobacion == "Aprobada");

        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            if (t.Length < LongitudMinimaTexto)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: $"El texto debe tener al menos {LongitudMinimaTexto} letras.");
            }

            consulta = consulta.Where(h => EF.Functions.Like(h.Nombre, "%" + EscaparLike(t) + "%", "\\"));
        }

        if (!string.IsNullOrWhiteSpace(categoria))
        {
            var c = categoria.Trim();
            consulta = consulta.Where(h => h.Categoria == c);
        }

        var habilidades = await consulta
            .OrderBy(h => h.Nombre)
            .Take(Maximo)
            .Select(h => new HabilidadDto(h.Id, h.Nombre, h.Categoria))
            .ToListAsync(ct);

        return Ok(habilidades);
    }

    /// <summary>
    /// HU-02.01 criterio 4: un candidato o reclutador propone una habilidad que no está en el catálogo.
    /// Queda "Pendiente" y no se puede usar hasta que un administrador la apruebe.
    /// </summary>
    [HttpPost("propuestas")]
    [Authorize]
    public async Task<IActionResult> Proponer(PropuestaHabilidadSolicitud s, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var usuarioId) || usuarioId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (!TieneRol("Candidato") && !TieneRol("Reclutador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var nombre = ReglasHabilidad.Normalizar(s.Nombre);
        if (ReglasHabilidad.Validar(nombre) is { } error)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["nombre"] = [error] }));
        }

        var clave = ReglasHabilidad.Clave(nombre);
        var existente = (await db.Habilidades.AsNoTracking().ToListAsync(ct))
            .FirstOrDefault(h => ReglasHabilidad.Clave(h.Nombre) == clave);
        if (existente is not null)
        {
            var titulo = existente.EstadoAprobacion switch
            {
                ReglasHabilidad.Aprobada => $"«{existente.Nombre}» ya está en el catálogo.",
                ReglasHabilidad.Pendiente => $"«{existente.Nombre}» ya fue propuesta y espera aprobación.",
                _ => $"«{existente.Nombre}» fue revisada y no se aceptó en el catálogo."
            };
            return Problem(statusCode: StatusCodes.Status409Conflict, title: titulo);
        }

        var habilidad = new Habilidad
        {
            Id = Guid.CreateVersion7(),
            Nombre = nombre,
            Categoria = ReglasHabilidad.Categoria(s.Categoria),
            EstadoAprobacion = ReglasHabilidad.Pendiente,
            PropuestaPor = usuarioId
        };
        db.Habilidades.Add(habilidad);
        await db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, Dto(habilidad));
    }

    /// <summary>Las propuestas de la persona que inició sesión, con su estado.</summary>
    [HttpGet("propuestas/mias")]
    [Authorize]
    public async Task<IActionResult> MisPropuestas(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var usuarioId))
        {
            return Unauthorized();
        }

        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var lista = await db.Habilidades.AsNoTracking()
            .Where(h => h.PropuestaPor == usuarioId)
            .OrderBy(h => h.Nombre)
            .ToListAsync(ct);
        return Ok(lista.Select(Dto));
    }

    /// <summary>Solo administrador: propuestas en espera.</summary>
    [HttpGet("pendientes")]
    [Authorize]
    public Task<IActionResult> Pendientes(CancellationToken ct) =>
        Moderacion(ReglasHabilidad.Pendiente, ct);

    /// <summary>
    /// HU-08.03 c1: solo administrador. Filtra habilidades por estado (Pendiente por defecto, Aprobada, Rechazada o vacío para todas).
    /// </summary>
    [HttpGet("moderacion")]
    [Authorize]
    public async Task<IActionResult> Moderacion([FromQuery] string? estado, CancellationToken ct)
    {
        if (!TieneRol("Administrador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede revisar propuestas.");
        }

        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var filtro = ReglasModeracion.NormalizarEstadoHabilidad(estado, out var valido);
        if (!valido)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Estado invalido. Usa Pendiente, Aprobada, Rechazada o vacio.");
        }

        var consulta = db.Habilidades.AsNoTracking();
        if (filtro is not null)
        {
            consulta = consulta.Where(h => h.EstadoAprobacion == filtro);
        }

        var lista = await consulta.OrderBy(h => h.Nombre).ToListAsync(ct);
        return Ok(lista.Select(Dto));
    }

    /// <summary>HU-08.03 c4: consulta de bitácora inmutable para habilidades.</summary>
    [HttpGet("bitacora")]
    [Authorize]
    public async Task<IActionResult> Bitacora([FromQuery] Guid? habilidadId, CancellationToken ct)
    {
        if (!TieneRol("Administrador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede consultar la bitacora.");
        }

        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var consulta = db.Bitacora.AsNoTracking()
            .Where(b => b.EntidadTipo == ReglasModeracion.EntidadHabilidad);

        if (habilidadId is { } id && id != Guid.Empty)
        {
            consulta = consulta.Where(b => b.EntidadId == id);
        }

        var registros = await consulta
            .OrderByDescending(b => b.Fecha)
            .Select(b => new BitacoraModeracionDto(
                b.Id, b.EntidadTipo, b.EntidadId, b.AdministradorId, b.Accion, b.Motivo, b.Fecha))
            .ToListAsync(ct);

        return Ok(registros);
    }

    /// <summary>Solo administrador: la habilidad entra al catálogo (se puede corregir nombre, categoría y motivo).</summary>
    [HttpPost("{id:guid}/aprobar")]
    [Authorize]
    public Task<IActionResult> Aprobar(Guid id, AprobarHabilidadSolicitud? s, CancellationToken ct) =>
        Decidir(id, ReglasHabilidad.Aprobada, s, s?.Motivo, motivoObligatorio: false, ct);

    /// <summary>HU-08.03 c2: solo administrador; exige motivo obligatorio y guarda en bitacora_moderacion.</summary>
    [HttpPost("{id:guid}/rechazar")]
    [Authorize]
    public Task<IActionResult> Rechazar(Guid id, [FromBody] RechazarHabilidadSolicitud? s, CancellationToken ct) =>
        Decidir(id, ReglasHabilidad.Rechazada, null, s?.Motivo, motivoObligatorio: true, ct);

    private async Task<IActionResult> Decidir(
        Guid id,
        string estado,
        AprobarHabilidadSolicitud? s,
        string? motivo,
        bool motivoObligatorio,
        CancellationToken ct)
    {
        if (!TieneRol("Administrador") || UsuarioId() is not { } adminId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede revisar propuestas.");
        }

        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        string motivoFinal;
        if (motivoObligatorio || !string.IsNullOrWhiteSpace(motivo))
        {
            if (ReglasModeracion.ValidarMotivo(motivo) is { } errorMotivo)
            {
                return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
                {
                    ["motivo"] = [errorMotivo]
                }));
            }

            motivoFinal = motivo!.Trim();
        }
        else
        {
            motivoFinal = ReglasModeracion.MotivoAprobacionHabilidadPorDefecto;
        }

        var habilidad = await db.Habilidades.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (habilidad is null)
        {
            return NotFound();
        }

        if (habilidad.EstadoAprobacion != ReglasHabilidad.Pendiente)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: $"Esta propuesta ya está {habilidad.EstadoAprobacion.ToLowerInvariant()}.");
        }

        if (estado == ReglasHabilidad.Aprobada && s is not null)
        {
            if (!string.IsNullOrWhiteSpace(s.Nombre))
            {
                var nombre = ReglasHabilidad.Normalizar(s.Nombre);
                if (ReglasHabilidad.Validar(nombre) is { } error)
                {
                    return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["nombre"] = [error] }));
                }

                var clave = ReglasHabilidad.Clave(nombre);
                var repetida = (await db.Habilidades.AsNoTracking().Where(h => h.Id != id).ToListAsync(ct))
                    .Any(h => ReglasHabilidad.Clave(h.Nombre) == clave);
                if (repetida)
                {
                    return Problem(statusCode: StatusCodes.Status409Conflict, title: $"Ya existe una habilidad llamada «{nombre}».");
                }

                habilidad.Nombre = nombre;
            }

            if (!string.IsNullOrWhiteSpace(s.Categoria))
            {
                habilidad.Categoria = ReglasHabilidad.Categoria(s.Categoria);
            }
        }

        habilidad.EstadoAprobacion = estado;
        db.Bitacora.Add(new BitacoraModeracion
        {
            Id = Guid.CreateVersion7(),
            EntidadTipo = ReglasModeracion.EntidadHabilidad,
            EntidadId = habilidad.Id,
            AdministradorId = adminId,
            Accion = estado == ReglasHabilidad.Aprobada
                ? ReglasModeracion.AccionAprobada
                : ReglasModeracion.AccionRechazada,
            Motivo = motivoFinal,
            Fecha = reloj.GetUtcNow().UtcDateTime
        });

        await db.SaveChangesAsync(ct);
        return Ok(Dto(habilidad));
    }

    private Guid? UsuarioId() =>
        Guid.TryParse(User.FindFirstValue("sub"), out var id) && id != Guid.Empty ? id : null;

    private bool TieneRol(string rol) =>
        string.Equals(User.FindFirstValue("role"), rol, StringComparison.OrdinalIgnoreCase);

    private static PropuestaHabilidadDto Dto(Habilidad h) =>
        new(h.Id, h.Nombre, h.Categoria, h.EstadoAprobacion, h.PropuestaPor);

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}