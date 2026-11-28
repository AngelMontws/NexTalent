using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexTalent.Vacantes.Infrastructure.Persistence;

namespace NexTalent.Vacantes.Api.Controllers;

public sealed record ResultadoBusquedaVacantes(
    int Pagina, int TamanoPagina, int Total, IReadOnlyList<TarjetaVacanteDto> Items);

public sealed record HabilidadVacanteDto(
    Guid HabilidadId, string Nombre, string Categoria, string Nivel, bool EsRequerida);

public sealed record VacanteDetalleDto(
    Guid Id,
    string Titulo,
    string Descripcion,
    string? Actividades,
    string? Beneficios,
    Guid EmpresaId,
    string NombreEmpresa,
    bool EmpresaVerificada,
    decimal IndiceRespuestaPct,
    decimal SalarioMin,
    decimal SalarioMax,
    string TipoSalario,
    string Modalidad,
    string Jornada,
    string Ubicacion,
    DateTime? PublicadaEn,
    DateTime? ExpiraEn,
    IReadOnlyList<HabilidadVacanteDto> Habilidades);

/// <summary>Búsqueda y detalle público de vacantes (EP-04). Por el gateway: /api/vacantes.</summary>
[ApiController]
[Route("vacantes")]
public sealed class VacantesController(IServiceProvider servicios) : ControllerBase
{
    private static readonly string[] Modalidades = ["Presencial", "Hibrido", "Remoto"];

    /// <summary>
    /// Filtros: texto, salarioMin, modalidad, ubicacion, jornada, pagina, tamanoPagina (máx. 50).
    /// habilidades se repite por habilidad, con formato "guid" o "guid:nivelMinimo" (1 a 3).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Buscar(
        [FromQuery] string? texto,
        [FromQuery] decimal? salarioMin,
        [FromQuery] string? modalidad,
        [FromQuery] string? ubicacion,
        [FromQuery] string? jornada,
        [FromQuery] string[]? habilidades,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        if (servicios.GetService<BuscadorVacantesDapper>() is not { } buscador)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        if (salarioMin is <= 0)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "salarioMin debe ser mayor a 0.");
        }

        string? modalidadCanonica = null;
        if (!string.IsNullOrWhiteSpace(modalidad))
        {
            modalidadCanonica = Modalidades.FirstOrDefault(
                m => string.Equals(m, modalidad.Trim(), StringComparison.OrdinalIgnoreCase));
            if (modalidadCanonica is null)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: "modalidad debe ser Presencial, Hibrido o Remoto.");
            }
        }

        if (!TryLeerHabilidades(habilidades, out var filtrosHabilidad))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "habilidades debe tener formato 'guid' o 'guid:nivel' (nivel 1 a 3).");
        }

        var paginaSegura = Math.Max(1, pagina);
        var tamanoSeguro = Math.Clamp(tamanoPagina, 1, 50);

        var filas = await buscador.BuscarAsync(
            new FiltroBusquedaVacantes(
                texto, salarioMin, modalidadCanonica, ubicacion, jornada,
                filtrosHabilidad, paginaSegura, tamanoSeguro),
            ct);

        return Ok(new ResultadoBusquedaVacantes(
            paginaSegura, tamanoSeguro, filas.Count > 0 ? filas[0].TotalResultados : 0, filas));
    }

    /// <summary>Solo vacantes Publicadas: las ocultas, cerradas, caducadas y borradores responden 404.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detalle(Guid id, CancellationToken ct)
    {
        if (servicios.GetService<VacantesDbContext>() is not { } db)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        var vacante = await db.Vacantes.AsNoTracking()
            .Where(v => v.Id == id && v.Estado == "Publicada")
            .Select(v => new VacanteDetalleDto(
                v.Id,
                v.Titulo,
                v.Descripcion,
                v.Actividades,
                v.Beneficios,
                v.EmpresaId,
                v.Empresa.Nombre,
                v.Empresa.Verificada,
                v.Empresa.IndiceRespuestaPct,
                v.SalarioMin,
                v.SalarioMax,
                v.TipoSalario,
                v.Modalidad,
                v.Jornada,
                v.Ubicacion,
                v.PublicadaEn,
                v.ExpiraEn,
                v.Habilidades
                    .OrderByDescending(h => h.EsRequerida)
                    .ThenBy(h => h.Habilidad.Nombre)
                    .Select(h => new HabilidadVacanteDto(
                        h.HabilidadId,
                        h.Habilidad.Nombre,
                        h.Habilidad.Categoria,
                        h.Nivel == 1 ? "Basico" : h.Nivel == 2 ? "Intermedio" : "Avanzado",
                        h.EsRequerida))
                    .ToList()))
            .FirstOrDefaultAsync(ct);

        return vacante is null ? NotFound() : Ok(vacante);
    }

    private static bool TryLeerHabilidades(string[]? entrada, out List<FiltroHabilidad> filtros)
    {
        filtros = [];
        foreach (var item in entrada ?? [])
        {
            var partes = item.Split(':', 2, StringSplitOptions.TrimEntries);
            if (!Guid.TryParse(partes[0], out var id) || id == Guid.Empty)
            {
                return false;
            }

            byte? nivel = null;
            if (partes.Length == 2)
            {
                if (!byte.TryParse(partes[1], out var n) || n is < 1 or > 3)
                {
                    return false;
                }

                nivel = n;
            }

            filtros.Add(new FiltroHabilidad(id, nivel));
        }

        return filtros.Count <= 15;
    }
}