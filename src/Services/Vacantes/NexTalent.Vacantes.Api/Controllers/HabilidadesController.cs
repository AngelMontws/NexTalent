using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexTalent.Vacantes.Infrastructure.Persistence;

namespace NexTalent.Vacantes.Api.Controllers;

public sealed record HabilidadDto(Guid Id, string Nombre, string Categoria);

/// <summary>Catálogo normalizado de habilidades (HU-02.01, HU-03.02). Por el gateway: /api/habilidades.</summary>
[ApiController]
[Route("habilidades")]
public sealed class HabilidadesController(IServiceProvider servicios) : ControllerBase
{
    private const int Maximo = 100;
    private const int LongitudMinimaTexto = 2;

    /// <summary>Solo habilidades Aprobadas. texto (mínimo 2 letras) y categoria son filtros opcionales.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string? texto, [FromQuery] string? categoria, CancellationToken ct)
    {
        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var consulta = db.Habilidades.AsNoTracking().Where(h => h.EstadoAprobacion == "Aprobada");

        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            if (t.Length < LongitudMinimaTexto)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: $"El texto debe tener al menos {LongitudMinimaTexto} letras.");
            }

            consulta = consulta.Where(h => EF.Functions.Like(h.Nombre, "%" + EscaparLike(t) + "%", "\\"));
        }

        if (!string.IsNullOrWhiteSpace(categoria))
        {
            var c = categoria.Trim();
            consulta = consulta.Where(h => h.Categoria == c);
        }

        var habilidades = await consulta
            .OrderBy(h => h.Nombre)
            .Take(Maximo)
            .Select(h => new HabilidadDto(h.Id, h.Nombre, h.Categoria))
            .ToListAsync(ct);

        return Ok(habilidades);
    }

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}