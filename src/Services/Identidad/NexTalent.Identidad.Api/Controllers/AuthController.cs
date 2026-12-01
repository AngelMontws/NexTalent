using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexTalent.Identidad.Application.Auth;
using NexTalent.Identidad.Infrastructure.Auth;
using NexTalent.Identidad.Infrastructure.Registro;

namespace NexTalent.Identidad.Api.Controllers;

public sealed record SolicitudLogin(
    [Required(AllowEmptyStrings = false), MaxLength(256)] string Email,
    [Required(AllowEmptyStrings = false), MaxLength(256)] string Password);

public sealed record RespuestaLogin(string AccessToken);

public sealed record SolicitudReenvioVerificacion(
    [Required(AllowEmptyStrings = false), EmailAddress, MaxLength(256)] string Email);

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
            var resultado = await servicio.AutenticarAsync(solicitud.Email, solicitud.Password, ct);
            if (resultado.AccessToken is { } token)
            {
                return Ok(new RespuestaLogin(token));
            }

            if (resultado.BloqueadoHasta is { } bloqueadoHasta)
            {
                var reloj = servicios.GetService<TimeProvider>() ?? TimeProvider.System;
                var restantes = Math.Max(1, (int)Math.Ceiling((bloqueadoHasta - reloj.GetUtcNow()).TotalMinutes));
                var sufijo = restantes == 1 ? "1 minuto" : $"{restantes} minutos";
                return Problem(
                    statusCode: StatusCodes.Status423Locked,
                    title: $"Demasiados intentos fallidos. Tu cuenta está bloqueada temporalmente por seguridad ({sufijo} restantes).");
            }

            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Correo o contraseña incorrectos");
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

    /// <summary>HU-01.01 c3: valida el token de 24 h y marca email_verificado = 1.</summary>
    [HttpGet("verificar")]
    [AllowAnonymous]
    public async Task<IActionResult> Verificar([FromQuery] string? token, CancellationToken ct)
    {
        if (servicios.GetService<ServicioVerificacionCorreo>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return await servicio.VerificarAsync(token, ct) switch
        {
            ResultadoVerificacionCorreo.Verificado => Ok(new
            {
                verificado = true,
                mensaje = "Correo verificado correctamente."
            }),
            ResultadoVerificacionCorreo.YaUsado => Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Este enlace de verificación ya fue utilizado."
            }),
            ResultadoVerificacionCorreo.Expirado => Problem(
                statusCode: StatusCodes.Status410Gone,
                title: "El enlace de verificación expiró (vigencia de 24 horas). Solicita uno nuevo."),
            _ => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "El enlace de verificación no es válido.")
        };
    }

    /// <summary>Solicita un nuevo enlace de verificación (respuesta neutra para no revelar cuentas).</summary>
    [HttpPost("verificar/reenviar")]
    [AllowAnonymous]
    public async Task<IActionResult> ReenviarVerificacion(SolicitudReenvioVerificacion solicitud, CancellationToken ct)
    {
        if (servicios.GetService<ServicioVerificacionCorreo>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        await servicio.SolicitarReenvioAsync(solicitud.Email, ct);
        return Accepted(new
        {
            mensaje = "Si el correo existe y aún no está verificado, enviaremos un nuevo enlace válido por 24 horas."
        });
    }
}