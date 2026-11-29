using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Infrastructure.Registro;

namespace NexTalent.Identidad.Api.Controllers;

public sealed record SolicitudDecisionEmpresa(string? Motivo);

/// <summary>
/// Por el gateway: /api/empresas/**.
/// HU-01.02: registro de empresa con RFC. HU-08.01: cola de verificación del administrador.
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

    private Guid? UsuarioId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) && id != Guid.Empty ? id : null;

    private bool TieneRol(string rol) =>
        string.Equals(User.FindFirstValue("role"), rol, StringComparison.OrdinalIgnoreCase);
}
