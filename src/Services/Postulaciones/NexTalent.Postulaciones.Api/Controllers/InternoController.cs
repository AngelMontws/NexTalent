using Microsoft.AspNetCore.Mvc;
using NexTalent.Postulaciones.Application;

namespace NexTalent.Postulaciones.Api.Controllers;

public sealed record SolicitudInterna(Guid CandidatoId, Guid VacanteId);

/// <summary>YaEnviadas: vacantes que Notificaciones ya mandó a esta persona (no se repiten, HU-07.02).</summary>
public sealed record SolicitudSugerencias(Guid CandidatoId, List<Guid>? YaEnviadas, int? Maximo);

/// <summary>
/// Solo para Notificaciones (HU-07.03). El gateway no enruta /interno; ademas exige X-Internal-Api-Key.
/// </summary>
[ApiController]
[Route("interno/postulaciones")]
public sealed class InternoController(IConfiguration configuracion, IServiceProvider servicios) : ControllerBase
{
    public const string Cabecera = "X-Internal-Api-Key";

    [HttpPost]
    public async Task<IActionResult> Postular(SolicitudInterna solicitud, CancellationToken ct)
    {
        var esperada = configuracion["Interno:ApiKey"];
        if (esperada is not { Length: >= Seguridad.BytesMinimosClave })
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Clave interna no configurada.");
        }

        if (!Seguridad.ClaveInternaValida(Request.Headers[Cabecera], esperada))
        {
            return Unauthorized();
        }

        if (servicios.GetService<ServicioCandidato>() is not { } servicio)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return Ok(await servicio.PostularDesdeWhatsappAsync(solicitud.CandidatoId, solicitud.VacanteId, ct));
    }

    /// <summary>HU-07.02: hasta 3 vacantes compatibles para la alerta P-01 de WhatsApp.</summary>
    [HttpPost("sugerencias")]
    public async Task<IActionResult> Sugerencias(SolicitudSugerencias solicitud, CancellationToken ct)
    {
        var esperada = configuracion["Interno:ApiKey"];
        if (esperada is not { Length: >= Seguridad.BytesMinimosClave })
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Clave interna no configurada.");
        }

        if (!Seguridad.ClaveInternaValida(Request.Headers[Cabecera], esperada))
        {
            return Unauthorized();
        }

        if (servicios.GetService<ServicioAlertas>() is not { } alertas)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return Ok(await alertas.SugerirAsync(
            solicitud.CandidatoId, solicitud.YaEnviadas ?? [], solicitud.Maximo ?? ServicioAlertas.MaximoPorAlerta, ct));
    }

    [HttpPost("{id:guid}/recordatorio-enviado")]
    public async Task<IActionResult> MarcarRecordatorioEnviado(Guid id, CancellationToken ct)
    {
        var esperada = configuracion["Interno:ApiKey"];
        if (esperada is not { Length: >= Seguridad.BytesMinimosClave })
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Clave interna no configurada.");
        }

        if (!Seguridad.ClaveInternaValida(Request.Headers[Cabecera], esperada))
        {
            return Unauthorized();
        }

        if (servicios.GetService<ServicioCierre>() is not { } cierre)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        return await cierre.MarcarRecordatorioAsync(id, ct) ? NoContent() : NotFound();
    }
}
