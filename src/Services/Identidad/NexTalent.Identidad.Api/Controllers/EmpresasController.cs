using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Infrastructure.Registro;

namespace NexTalent.Identidad.Api.Controllers;

public sealed record SolicitudDecisionEmpresa(string? Motivo);

/// <summary>
/// Por el gateway: /api/empresas/**.
/// HU-01.02: registro de empresa con RFC y aprobación de reclutadores. HU-08.01: cola de verificación del administrador.
/// </summary>
[ApiController]
[Route("empresas")]
public sealed class EmpresasController(IServiceProvider servicios) : ControllerBase
{
    /// <summary>Crea la empresa (Pendiente) y su reclutador. Si el RFC ya existe, el reclutador se une pendiente de aprobación.</summary>
    [HttpPost("registro")]
    [AllowAnonymous]
    public async Task<IActionResult> Registrar(SolicitudRegistroEmpresa solicitud, CancellationToken ct)
    {
        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var r = await servicio.RegistrarAsync(solicitud, ct);
        return r.Estado switch
        {
            EstadoRegistro.Creado => StatusCode(StatusCodes.Status201Created, r.Empresa),
            EstadoRegistro.EmailDuplicado => Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Este correo ya tiene una cuenta."
            }),
            _ => ValidationProblem(new ValidationProblemDetails(r.Errores ?? []))
        };
    }

    /// <summary>El reclutador consulta su empresa: si está verificada puede publicar.</summary>
    [HttpGet("mia")]
    [Authorize]
    public async Task<IActionResult> Mia(CancellationToken ct)
    {
        if (!TieneRol("Reclutador") || UsuarioId() is not { } id)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return await servicio.MiEmpresaAsync(id, ct) is { } empresa ? Ok(empresa) : NotFound();
    }

    /// <summary>REC-20: el reclutador actualiza su nombre de contacto, nombre comercial y sitio web https:// de su empresa.</summary>
    [HttpPut("mia")]
    [Authorize]
    public async Task<IActionResult> ActualizarMia(SolicitudActualizarMiEmpresa solicitud, CancellationToken ct)
    {
        if (!TieneRol("Reclutador") || UsuarioId() is not { } id)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var r = await servicio.ActualizarMiEmpresaAsync(id, solicitud, ct);
        if (r.NoEncontrado)
        {
            return NotFound();
        }

        return r.Empresa is { } empresa
            ? Ok(empresa)
            : ValidationProblem(new ValidationProblemDetails(r.Errores ?? []));
    }

    /// <summary>HU-01.02 c2: un reclutador aprobado lista a los reclutadores de su empresa.</summary>
    [HttpGet("mia/reclutadores")]
    [Authorize]
    public async Task<IActionResult> ListarReclutadoresPropios(CancellationToken ct)
    {
        if (!TieneRol("Reclutador") || UsuarioId() is not { } id)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var (permitido, reclutadores) = await servicio.ListarReclutadoresDeMiEmpresaAsync(id, ct);
        return permitido
            ? Ok(reclutadores)
            : Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "Tu cuenta de reclutador aun no esta aprobada por tu empresa.");
    }

    /// <summary>HU-01.02 c2: un reclutador aprobado aprueba a un reclutador pendiente de su misma empresa.</summary>
    [HttpPost("mia/reclutadores/{reclutadorId:guid}/aprobar")]
    [Authorize]
    public async Task<IActionResult> AprobarReclutadorPropio(Guid reclutadorId, CancellationToken ct)
    {
        if (!TieneRol("Reclutador") || UsuarioId() is not { } id)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return MapearResultadoAprobacion(await servicio.AprobarReclutadorPorEmpresaAsync(id, reclutadorId, ct));
    }

    /// <summary>Solo administrador. estado: Pendiente (por defecto), Aprobada, Rechazada o vacío para todas.</summary>
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Listar([FromQuery] string? estado, CancellationToken ct)
    {
        if (!TieneRol("Administrador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede verificar empresas.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var filtro = estado is null ? ReglasEmpresa.Pendiente : estado.Trim() is { Length: > 0 } e ? e : null;
        return Ok(await servicio.ListarAsync(filtro, ct));
    }

    /// <summary>Solo administrador: lista los reclutadores de una empresa.</summary>
    [HttpGet("{id:guid}/reclutadores")]
    [Authorize]
    public async Task<IActionResult> ListarReclutadores(Guid id, CancellationToken ct)
    {
        if (!TieneRol("Administrador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede consultar reclutadores.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return await servicio.ListarReclutadoresAsync(id, ct) is { } lista ? Ok(lista) : NotFound();
    }

    /// <summary>Solo administrador: aprueba un reclutador pendiente de una empresa ya aprobada.</summary>
    [HttpPost("{id:guid}/reclutadores/{reclutadorId:guid}/aprobar")]
    [Authorize]
    public async Task<IActionResult> AprobarReclutador(Guid id, Guid reclutadorId, CancellationToken ct)
    {
        if (!TieneRol("Administrador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede aprobar reclutadores.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return MapearResultadoAprobacion(await servicio.AprobarReclutadorPorAdminAsync(id, reclutadorId, ct));
    }

    [HttpPost("{id:guid}/aprobar")]
    [Authorize]
    public Task<IActionResult> Aprobar(Guid id, SolicitudDecisionEmpresa s, CancellationToken ct) => Decidir(id, true, s.Motivo, ct);

    [HttpPost("{id:guid}/rechazar")]
    [Authorize]
    public Task<IActionResult> Rechazar(Guid id, SolicitudDecisionEmpresa s, CancellationToken ct) => Decidir(id, false, s.Motivo, ct);

    private async Task<IActionResult> Decidir(Guid id, bool aprobar, string? motivo, CancellationToken ct)
    {
        if (!TieneRol("Administrador") || UsuarioId() is not { } admin)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede verificar empresas.");
        }

        if (servicios.GetService<ServicioEmpresas>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return await servicio.DecidirAsync(admin, id, aprobar, motivo, ct) switch
        {
            ResultadoDecision.Hecha => NoContent(),
            ResultadoDecision.NoEncontrada => NotFound(),
            ResultadoDecision.YaDecidida => Problem(statusCode: StatusCodes.Status409Conflict, title: "Esta empresa ya fue revisada."),
            _ => ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["motivo"] = [ReglasEmpresa.ValidarMotivo(motivo) ?? "Motivo no válido."]
            }))
        };
    }

    private IActionResult MapearResultadoAprobacion(ResultadoAprobacionReclutador resultado) => resultado switch
    {
        ResultadoAprobacionReclutador.Aprobado => NoContent(),
        ResultadoAprobacionReclutador.NoEncontrado => NotFound(),
        ResultadoAprobacionReclutador.YaAprobado => Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Este reclutador ya fue aprobado."),
        ResultadoAprobacionReclutador.EmpresaNoAprobada => Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "La empresa debe estar aprobada antes de aprobar reclutadores."),
        _ => Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "Tu cuenta de reclutador aun no esta aprobada por tu empresa.")
    };

    private Guid? UsuarioId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) && id != Guid.Empty ? id : null;

    private bool TieneRol(string rol) =>
        string.Equals(User.FindFirstValue("role"), rol, StringComparison.OrdinalIgnoreCase);
}