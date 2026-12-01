using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Infrastructure;

namespace NexTalent.Identidad.Api.Controllers;

/// <summary>
/// Foto de perfil del candidato o del reclutador (máx. 100 KB, JPG/PNG/WebP).
/// Por el gateway: /api/cuenta/foto. Viaja como data URL en JSON para mostrarla directo en &lt;img&gt;.
/// </summary>
[ApiController]
[Route("cuenta/foto")]
[Authorize(Policy = Seguridad.PoliticaCandidatoOReclutador)]
public sealed class FotoPerfilController(IServiceProvider servicios) : ControllerBase
{
    public sealed record FotoPerfilDto(string Datos);

    [HttpGet]
    public async Task<IActionResult> Obtener(CancellationToken ct)
    {
        if (UsuarioId() is not { } id) return Unauthorized();
        if (Almacen() is not { } almacen) return SinBase();

        Response.Headers.CacheControl = "no-store";
        return await almacen.ObtenerAsync(id, ct) is { } foto
            ? Ok(new FotoPerfilDto($"data:{foto.Tipo};base64,{Convert.ToBase64String(foto.Contenido)}"))
            : NoContent();
    }

    [HttpPut]
    [RequestSizeLimit(ReglasFotoPerfil.TamanoMaximo * 2)]
    public async Task<IActionResult> Guardar(FotoPerfilDto solicitud, CancellationToken ct)
    {
        if (UsuarioId() is not { } id) return Unauthorized();
        if (Almacen() is not { } almacen) return SinBase();

        var datos = solicitud.Datos ?? string.Empty;
        var coma = datos.IndexOf(',');
        var base64 = datos.StartsWith("data:", StringComparison.Ordinal) && coma > 0 ? datos[(coma + 1)..] : datos;
        byte[] contenido;
        try
        {
            contenido = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            return Error("La imagen no es válida.");
        }

        var (tipo, motivo) = ReglasFotoPerfil.Validar(contenido);
        if (motivo is not null) return Error(motivo);

        if (!await almacen.GuardarAsync(id, contenido, tipo!, ct)) return NotFound();
        return Ok(new FotoPerfilDto($"data:{tipo};base64,{Convert.ToBase64String(contenido)}"));
    }

    [HttpDelete]
    public async Task<IActionResult> Quitar(CancellationToken ct)
    {
        if (UsuarioId() is not { } id) return Unauthorized();
        if (Almacen() is not { } almacen) return SinBase();

        await almacen.BorrarAsync(id, ct);
        return NoContent();
    }

    private AlmacenFotoPerfil? Almacen() => servicios.GetService<AlmacenFotoPerfil>();

    private ObjectResult SinBase() =>
        Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");

    private IActionResult Error(string motivo) =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["foto"] = [motivo] }));

    private Guid? UsuarioId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) && id != Guid.Empty ? id : null;
}
