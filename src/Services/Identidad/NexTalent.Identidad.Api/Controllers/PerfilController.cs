using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexTalent.Identidad.Application;

namespace NexTalent.Identidad.Api.Controllers;

[ApiController]
[Authorize]
[Route("perfil")]
public sealed class PerfilController(IServiceProvider servicios) : ControllerBase
{
    [HttpPut("me")]
    [Authorize(Policy = Seguridad.PoliticaCandidato)]
    public Task<IActionResult> Actualizar(ActualizarPerfilRequest solicitud, CancellationToken ct) =>
        Ejecutar(async (s, id) => Ok(await s.ActualizarAsync(id, solicitud, ct)));

    [HttpGet("me")]
    [Authorize(Policy = Seguridad.PoliticaCandidato)]
    public Task<IActionResult> Mio(CancellationToken ct) =>
        Ejecutar(async (s, id) => Ok(await s.ObtenerAsync(id, true, ct)));

    [HttpGet("{candidatoId:guid}")]
    [Authorize(Policy = Seguridad.PoliticaCandidatoOReclutador)]
    public Task<IActionResult> Obtener(Guid candidatoId, CancellationToken ct) =>
        Ejecutar(async (s, id) =>
        {
            var esCandidato = Seguridad.TieneRol(User, Seguridad.RolCandidato);
            if (esCandidato && candidatoId != id)
            {
                return Forbid();
            }

            return Ok(await s.ObtenerAsync(candidatoId, esCandidato, ct));
        });

    private async Task<IActionResult> Ejecutar(Func<IServicioPerfil, Guid, Task<IActionResult>> accion)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var id) || id == Guid.Empty)
        {
            return Unauthorized();
        }

        if (servicios.GetService<IServicioPerfil>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        try
        {
            return await accion(servicio, id);
        }
        catch (PerfilInvalidoException ex)
        {
            return ValidationProblem(new ValidationProblemDetails(ex.Errores));
        }
        catch (PerfilNoEncontradoException)
        {
            return NotFound();
        }
        catch (PerfilConflictoException ex)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: ex.Message);
        }
        catch (MensajeriaNoDisponibleException ex)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: ex.Message);
        }
    }
}