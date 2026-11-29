using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Api.Controllers;

public sealed record SolicitudVincularWhatsapp(string Numero, bool AceptaAvisos);
public sealed record SolicitudVerificarWhatsapp(string Codigo);

/// <summary>Numero: los 10 digitos nacionales, solo si esta vinculado (con consentimiento vigente).</summary>
public sealed record EstadoVinculacionWhatsapp(bool Vinculado, string? Numero);

/// <summary>
/// HU-07.01: vinculacion opt-in de numero telefonico con codigo OTP de 6 digitos. Requiere JWT.
/// </summary>
[ApiController]
[Authorize]
[Route("whatsapp")]
public sealed class WhatsappVinculacionController(IServiceProvider servicios) : ControllerBase
{
    /// <summary>HU-07.01: para que "Mi cuenta" muestre si el numero ya esta vinculado al volver a entrar.</summary>
    [HttpGet("vinculacion")]
    public async Task<IActionResult> Estado(CancellationToken ct)
    {
        if (ObtenerUsuarioId(User) is not { } usuarioId)
        {
            return Unauthorized();
        }

        if (servicios.GetService<NotificacionesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var contacto = await db.Contactos.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .Select(c => new { c.TelefonoWhatsapp, c.WhatsappOptIn })
            .FirstOrDefaultAsync(ct);

        var vinculado = contacto is { WhatsappOptIn: true, TelefonoWhatsapp.Length: > 0 };
        var digitos = vinculado ? new string(contacto!.TelefonoWhatsapp!.Where(char.IsDigit).ToArray()) : null;
        return Ok(new EstadoVinculacionWhatsapp(vinculado, digitos is { Length: >= 10 } ? digitos[^10..] : null));
    }

    [HttpPost("vincular")]
    public async Task<IActionResult> Vincular(SolicitudVincularWhatsapp solicitud, CancellationToken ct)
    {
        if (ObtenerUsuarioId(User) is not { } usuarioId)
        {
            return Unauthorized();
        }

        if (servicios.GetService<ServicioVinculacion>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var respuesta = await servicio.SolicitarCodigoAsync(usuarioId, solicitud.Numero, solicitud.AceptaAvisos, ct);
        return respuesta.Exito ? Ok(respuesta) : BadRequest(respuesta);
    }

    [HttpPost("verificar")]
    public async Task<IActionResult> Verificar(SolicitudVerificarWhatsapp solicitud, CancellationToken ct)
    {
        if (ObtenerUsuarioId(User) is not { } usuarioId)
        {
            return Unauthorized();
        }

        if (servicios.GetService<ServicioVinculacion>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var respuesta = await servicio.VerificarAsync(usuarioId, solicitud.Codigo, ct);
        return respuesta.Exito ? Ok(respuesta) : BadRequest(respuesta);
    }

    private static Guid? ObtenerUsuarioId(ClaimsPrincipal usuario)
    {
        var texto = usuario.FindFirstValue("sub") ?? usuario.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(texto, out var id) && id != Guid.Empty ? id : null;
    }
}
