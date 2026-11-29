using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Infrastructure;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Api.Controllers;

/// <summary>SOLO DESARROLLO: botón «Postularme» que se simula tocar.</summary>
public sealed record SolicitudBotonSimulado(string IdAlerta, string Boton);

/// <summary>
/// SOLO DESARROLLO: lo que el simulador "envió" por WhatsApp a los números de la persona que inició sesión
/// (el de su vinculación en curso y el de su contacto). Sirve para leer el código de 6 dígitos en la demo.
/// En cualquier otro ambiente responde 404, porque el simulador guarda los códigos en claro.
/// </summary>
[ApiController]
[Authorize]
[Route("whatsapp/simulador")]
public sealed class SimuladorWhatsappController(IServiceProvider servicios, IHostEnvironment ambiente) : ControllerBase
{
    private const int Maximo = 20;

    [HttpGet]
    public async Task<IActionResult> Mios(CancellationToken ct)
    {
        if (!ambiente.IsDevelopment()
            || servicios.GetService<SimuladorWhatsapp>() is not { } simulador
            || servicios.GetService<NotificacionesDbContext>() is not { } db)
        {
            return NotFound();
        }

        if (!Guid.TryParse(User.FindFirstValue("sub"), out var usuario))
        {
            return Unauthorized();
        }

        var telefonos = (await db.CodigosWhatsapp.AsNoTracking().Where(x => x.UsuarioId == usuario).Select(x => x.Telefono).ToListAsync(ct))
            .Concat(await db.Contactos.AsNoTracking().Where(x => x.UsuarioId == usuario).Select(x => x.TelefonoWhatsapp).ToListAsync(ct))
            .OfType<string>()
            .ToHashSet();

        return Ok(simulador.Enviados.Where(m => telefonos.Contains(m.Telefono)).Reverse().Take(Maximo));
    }

    /// <summary>SOLO DESARROLLO: manda ya la alerta P-01 a quien inició sesión, sin esperar las 9:00.</summary>
    [HttpPost("alertas")]
    public async Task<IActionResult> EnviarAlerta(CancellationToken ct)
    {
        if (!ambiente.IsDevelopment() || servicios.GetService<ServicioAlertasVacantes>() is not { } alertas)
        {
            return NotFound();
        }

        if (!Guid.TryParse(User.FindFirstValue("sub"), out var usuario))
        {
            return Unauthorized();
        }

        var enviadas = await alertas.EnviarAsync(usuario, forzar: true, ct);
        return Ok(new
        {
            enviadas,
            mensaje = enviadas > 0
                ? "Alerta enviada al simulador."
                : "No se envió: revisa que tu WhatsApp esté vinculado, que elegiste frecuencia y que haya vacantes compatibles nuevas."
        });
    }

    /// <summary>SOLO DESARROLLO: simula que la persona toca un botón «Postularme» de una alerta (mismo camino que el webhook).</summary>
    [HttpPost("boton")]
    public async Task<IActionResult> TocarBoton(SolicitudBotonSimulado solicitud, CancellationToken ct)
    {
        if (!ambiente.IsDevelopment()
            || servicios.GetService<ServicioWebhook>() is not { } webhook
            || servicios.GetService<NotificacionesDbContext>() is not { } db)
        {
            return NotFound();
        }

        if (!Guid.TryParse(User.FindFirstValue("sub"), out var usuario))
        {
            return Unauthorized();
        }

        var telefono = await db.Contactos.AsNoTracking().Where(c => c.UsuarioId == usuario)
            .Select(c => c.TelefonoWhatsapp).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(telefono))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Primero vincula tu WhatsApp.");
        }

        // Meta manda el número sin "+".
        await webhook.ProcesarAsync(
            LectorWebhook.Leer(SimuladorWhatsapp.WebhookBoton(telefono.TrimStart('+'), solicitud.IdAlerta, solicitud.Boton)), ct);
        return Ok();
    }

    /// <summary>
    /// SOLO DESARROLLO: correos simulados que recibió la persona que inició sesión (por ejemplo, el enlace de
    /// verificación de HU-01.01 c3). Vive en /whatsapp/simulador porque es la única ruta de simulador del gateway.
    /// </summary>
    [HttpGet("correos")]
    public IActionResult Correos()
    {
        if (!ambiente.IsDevelopment() || servicios.GetService<SimuladorCorreo>() is not { } simulador)
        {
            return NotFound();
        }

        var email = User.FindFirstValue("email") ?? User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        return Ok(simulador.Enviados
            .Where(c => string.Equals(c.Para, email, StringComparison.OrdinalIgnoreCase))
            .Reverse()
            .Take(Maximo)
            .Select(c => new { c.Id, c.Asunto, c.Texto, c.EnviadoEn }));
    }
}
