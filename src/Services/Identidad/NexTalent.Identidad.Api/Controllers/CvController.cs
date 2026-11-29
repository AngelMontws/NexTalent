using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Infrastructure;

namespace NexTalent.Identidad.Api.Controllers;

/// <summary>
/// HU-02.02 (CV en PDF, máx. 2 MB) y HU-06.01 (el reclutador lo abre desde el detalle del candidato).
/// Por el gateway: /api/perfil/me/cv y /api/perfil/{candidatoId}/cv.
/// </summary>
[ApiController]
[Route("perfil")]
[Authorize]
public sealed class CvController(IServiceProvider servicios) : ControllerBase
{
    [HttpPut("me/cv")]
    [RequestSizeLimit(ReglasCv.TamanoMaximo + 64 * 1024)]
    public async Task<IActionResult> Subir(IFormFile? archivo, CancellationToken ct)
    {
        if (!TieneRol(Seguridad.RolCandidato) || UsuarioId() is not { } id)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo los candidatos suben CV.");
        }

        if (servicios.GetService<AlmacenCv>() is not { } almacen)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Almacenamiento no configurado.");
        }

        if (archivo is null)
        {
            return Error("Selecciona tu CV en PDF.");
        }

        var inicio = new byte[5];
        await using var contenido = archivo.OpenReadStream();
        var leidos = await contenido.ReadAtLeastAsync(inicio, inicio.Length, throwOnEndOfStream: false, ct);
        if (ReglasCv.Validar(archivo.Length, inicio.AsSpan(0, leidos)) is { } motivo)
        {
            return Error(motivo);
        }

        contenido.Position = 0;
        return await almacen.GuardarAsync(id, contenido, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("me/cv")]
    public async Task<IActionResult> Quitar(CancellationToken ct)
    {
        if (!TieneRol(Seguridad.RolCandidato) || UsuarioId() is not { } id)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        return servicios.GetService<AlmacenCv>() is { } almacen && await almacen.BorrarAsync(id, ct) ? NoContent() : NotFound();
    }

    [HttpGet("me/cv")]
    public Task<IActionResult> Mio(CancellationToken ct) =>
        UsuarioId() is { } id && TieneRol(Seguridad.RolCandidato) ? Descargar(id, ct) : Task.FromResult<IActionResult>(Forbid());

    /// <summary>El reclutador (o el propio candidato) abre el CV. Igual que el perfil, sin CURP ni domicilio.</summary>
    [HttpGet("{candidatoId:guid}/cv")]
    public Task<IActionResult> DeCandidato(Guid candidatoId, CancellationToken ct)
    {
        var propio = TieneRol(Seguridad.RolCandidato) && UsuarioId() == candidatoId;
        return propio || TieneRol(Seguridad.RolReclutador)
            ? Descargar(candidatoId, ct)
            : Task.FromResult<IActionResult>(Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para ver este CV."));
    }

    private async Task<IActionResult> Descargar(Guid candidatoId, CancellationToken ct)
    {
        if (servicios.GetService<AlmacenCv>() is not { } almacen)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Almacenamiento no configurado.");
        }

        // inline: el navegador lo muestra en su visor de PDF; nosniff evita que lo interprete como otra cosa.
        Response.Headers.XContentTypeOptions = "nosniff";
        return await almacen.AbrirAsync(candidatoId, ct) is { } pdf
            ? File(pdf, ReglasCv.TipoContenido, $"CV-{candidatoId:N}.pdf", enableRangeProcessing: false)
            : NotFound();
    }

    private IActionResult Error(string motivo) =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["archivo"] = [motivo] }));

    private Guid? UsuarioId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) && id != Guid.Empty ? id : null;

    private bool TieneRol(string rol) => Seguridad.TieneRol(User, rol);
}
