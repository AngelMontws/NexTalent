using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NexTalent.Identidad.Application.Auth;
using NexTalent.Identidad.Infrastructure.Registro;

namespace NexTalent.Identidad.Api.Controllers;

public sealed record SolicitudLogin(
    [Required(AllowEmptyStrings = false), MaxLength(256)] string Email,
    [Required(AllowEmptyStrings = false), MaxLength(256)] string Password);

public sealed record RespuestaLogin(string AccessToken);

/// <summary>Por el gateway: /api/auth/**.</summary>
[ApiController]
[Route("auth")]
public sealed class AuthController(IServiceProvider servicios, ILogger<AuthController> log) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(SolicitudLogin solicitud, CancellationToken ct)
    {
        if (servicios.GetService<ServicioLogin>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        try
        {
            return await servicio.LoginAsync(solicitud.Email, solicitud.Password, ct) is { } token
                ? Ok(new RespuestaLogin(token))
                : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Correo o contraseña incorrectos");
        }
        catch (JwtNoConfiguradoException ex)
        {
            log.LogError(ex, "Login rechazado: configuracion JWT invalida.");
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Autenticacion no disponible: JWT no configurado.");
        }
    }

    [HttpPost("registro")]
    [ProducesResponseType(typeof(UsuarioRegistrado), StatusCodes.Status201Created)]
    public async Task<IActionResult> Registro(SolicitudRegistro solicitud, CancellationToken ct)
    {
        if (servicios.GetService<ServicioRegistro>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var r = await servicio.RegistrarAsync(solicitud, ct);
        return r.Estado switch
        {
            EstadoRegistro.Creado => Created($"/api/auth/usuarios/{r.Usuario!.Id}", r.Usuario),
            EstadoRegistro.EmailDuplicado => Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Este correo ya tiene una cuenta."
            }),
            EstadoRegistro.EmpresaNoEncontrada => NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "La empresa indicada no existe."
            }),
            _ => ValidationProblem(new ValidationProblemDetails(r.Errores!))
        };
    }
}