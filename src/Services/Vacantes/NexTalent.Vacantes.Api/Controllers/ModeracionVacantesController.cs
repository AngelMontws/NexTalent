using System.Security.Claims;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Vacantes.Domain;
using NexTalent.Vacantes.Infrastructure.Persistence;
using NexTalent.Vacantes.Infrastructure.Persistence.Entities;

namespace NexTalent.Vacantes.Api.Controllers;

public sealed record DecisionModeracionVacanteSolicitud(string? Motivo);

public sealed record VacanteModeracionDto(
    Guid Id,
    string Titulo,
    Guid EmpresaId,
    string NombreEmpresa,
    Guid ReclutadorId,
    decimal SalarioMin,
    decimal SalarioMax,
    string TipoSalario,
    string Modalidad,
    string Ubicacion,
    string Estado,
    int TotalReportes,
    IReadOnlyList<string> MotivosReporte,
    DateTime? UltimoReporteEn,
    DateTime CreadaEn);

public sealed record ResultadoModeracionVacanteDto(
    Guid VacanteId,
    string Estado,
    string Accion,
    string Motivo,
    long VersionEvento);

/// <summary>
/// HU-08.03: moderacion de vacantes reportadas/ocultas y consulta de bitacora inmutable.
/// Por el gateway: /api/vacantes/moderacion/** (solo Administrador).
/// </summary>
[ApiController]
[Route("vacantes/moderacion")]
[Authorize]
public sealed class ModeracionVacantesController(
    VacantesDbContext db,
    TimeProvider reloj,
    IServiceProvider servicios) : ControllerBase
{
    /// <summary>
    /// Lista vacantes para moderacion. estado: OcultaPorReportes/Pendiente (por defecto), Publicada/Aprobada, Cerrada/Rechazada o vacio para todas con reportes.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] string? estado, CancellationToken ct)
    {
        if (!TieneRol("Administrador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede moderar vacantes.");
        }

        if (!ReglasModeracion.TryNormalizarEstadoVacante(estado, out var filtro))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Estado invalido. Usa Pendiente, OcultaPorReportes, Aprobada, Publicada, Rechazada, Cerrada o vacio.");
        }

        var consulta = db.Vacantes.AsNoTracking();
        consulta = filtro switch
        {
            EstadoFiltroVacanteModeracion.OcultaPorReportes =>
                consulta.Where(v => v.Estado == ReglasReporteVacante.EstadoOcultaPorReportes),
            EstadoFiltroVacanteModeracion.Publicada =>
                consulta.Where(v => v.Estado == ReglasReporteVacante.EstadoPublicada && v.Reportes.Any()),
            EstadoFiltroVacanteModeracion.Cerrada =>
                consulta.Where(v => v.Estado == "Cerrada" && v.Reportes.Any()),
            _ =>
                consulta.Where(v => v.Estado == ReglasReporteVacante.EstadoOcultaPorReportes || v.Reportes.Any())
        };

        var filas = await consulta
            .OrderByDescending(v => v.Reportes.Count)
            .ThenBy(v => v.CreadaEn)
            .Select(v => new
            {
                v.Id,
                v.Titulo,
                v.EmpresaId,
                NombreEmpresa = v.Empresa.Nombre,
                v.ReclutadorId,
                v.SalarioMin,
                v.SalarioMax,
                v.TipoSalario,
                v.Modalidad,
                v.Ubicacion,
                v.Estado,
                TotalReportes = v.Reportes.Count,
                Motivos = v.Reportes.Select(r => r.MotivoTipo).ToList(),
                UltimoReporte = v.Reportes.Max(r => (DateTime?)r.Fecha),
                v.CreadaEn
            })
            .ToListAsync(ct);

        var resultado = filas.Select(v => new VacanteModeracionDto(
            v.Id,
            v.Titulo,
            v.EmpresaId,
            v.NombreEmpresa,
            v.ReclutadorId,
            v.SalarioMin,
            v.SalarioMax,
            v.TipoSalario,
            v.Modalidad,
            v.Ubicacion,
            v.Estado,
            v.TotalReportes,
            [.. v.Motivos.Distinct()],
            v.UltimoReporte,
            v.CreadaEn));

        return Ok(resultado);
    }

    /// <summary>HU-08.03 c4: consulta de bitacora inmutable (entidadTipo: Vacante por defecto, Habilidad o Todas).</summary>
    [HttpGet("bitacora")]
    public async Task<IActionResult> Bitacora(
        [FromQuery] string? entidadTipo,
        [FromQuery] Guid? entidadId,
        CancellationToken ct)
    {
        if (!TieneRol("Administrador"))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede consultar la bitacora.");
        }

        var consulta = db.Bitacora.AsNoTracking();
        var tipo = string.IsNullOrWhiteSpace(entidadTipo)
            ? ReglasModeracion.EntidadVacante
            : entidadTipo.Trim();

        if (!string.Equals(tipo, "Todas", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(tipo, ReglasModeracion.EntidadVacante, StringComparison.OrdinalIgnoreCase))
            {
                consulta = consulta.Where(b => b.EntidadTipo == ReglasModeracion.EntidadVacante);
            }
            else if (string.Equals(tipo, ReglasModeracion.EntidadHabilidad, StringComparison.OrdinalIgnoreCase))
            {
                consulta = consulta.Where(b => b.EntidadTipo == ReglasModeracion.EntidadHabilidad);
            }
            else
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: "entidadTipo invalido. Usa Vacante, Habilidad o Todas.");
            }
        }

        if (entidadId is { } id && id != Guid.Empty)
        {
            consulta = consulta.Where(b => b.EntidadId == id);
        }

        var registros = await consulta
            .OrderByDescending(b => b.Fecha)
            .Select(b => new BitacoraModeracionDto(
                b.Id, b.EntidadTipo, b.EntidadId, b.AdministradorId, b.Accion, b.Motivo, b.Fecha))
            .ToListAsync(ct);

        return Ok(registros);
    }

    /// <summary>
    /// Aprueba una vacante OcultaPorReportes: si sigue vigente vuelve a Publicada y publica VacantePublicada;
    /// si ya expiro mientras estaba oculta, la cierra por caducidad y publica VacanteCerrada.
    /// </summary>
    [HttpPost("{id:guid}/aprobar")]
    public async Task<IActionResult> Aprobar(
        Guid id,
        [FromBody] DecisionModeracionVacanteSolicitud? s,
        CancellationToken ct)
    {
        if (!TieneRol("Administrador") || UsuarioId() is not { } adminId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede moderar vacantes.");
        }

        string motivoFinal;
        if (!string.IsNullOrWhiteSpace(s?.Motivo))
        {
            if (ReglasModeracion.ValidarMotivo(s.Motivo) is { } errorMotivo)
            {
                return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
                {
                    ["motivo"] = [errorMotivo]
                }));
            }

            motivoFinal = s.Motivo.Trim();
        }
        else
        {
            motivoFinal = ReglasModeracion.MotivoAprobacionVacantePorDefecto;
        }

        if (servicios.GetService<IPublishEndpoint>() is not { } bus)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Mensajeria no configurada.");
        }

        var vacante = await db.Vacantes
            .Include(v => v.Empresa)
            .Include(v => v.Habilidades)
            .FirstOrDefaultAsync(v => v.Id == id, ct);

        if (vacante is null)
        {
            return NotFound();
        }

        if (!ReglasModeracion.PuedeAprobarVacante(vacante.Estado))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: $"Solo se pueden aprobar vacantes en estado '{ReglasReporteVacante.EstadoOcultaPorReportes}'.");
        }

        var ahora = reloj.GetUtcNow();
        ahora = new DateTimeOffset(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
        var ahoraUtc = ahora.UtcDateTime;

        vacante.VersionEvento++;

        if (vacante.ExpiraEn is { } exp && exp <= ahoraUtc)
        {
            vacante.Estado = "Cerrada";

            await bus.Publish(new VacanteCerrada(
                Guid.CreateVersion7(),
                ahora,
                vacante.Id,
                vacante.EmpresaId,
                vacante.Titulo,
                CausasCierre.Caducidad,
                ahora,
                vacante.VersionEvento), ct);
        }
        else
        {
            vacante.Estado = ReglasReporteVacante.EstadoPublicada;
            vacante.PublicadaEn ??= ahoraUtc;
            vacante.ExpiraEn ??= ahoraUtc.AddDays(ReglasVigenciaVacante.VigenciaDias);

            var publicadaDto = new DateTimeOffset(DateTime.SpecifyKind(vacante.PublicadaEn.Value, DateTimeKind.Utc));
            var expiraDto = new DateTimeOffset(DateTime.SpecifyKind(vacante.ExpiraEn.Value, DateTimeKind.Utc));

            await bus.Publish(new VacantePublicada(
                Guid.CreateVersion7(),
                ahora,
                vacante.Id,
                vacante.EmpresaId,
                vacante.Empresa.Nombre,
                vacante.Titulo,
                vacante.ReclutadorId,
                vacante.SalarioMin,
                vacante.SalarioMax,
                vacante.TipoSalario,
                publicadaDto,
                expiraDto,
                [.. vacante.Habilidades.Select(h => new HabilidadDeVacante(h.HabilidadId, NombreNivel(h.Nivel), h.EsRequerida))],
                vacante.VersionEvento), ct);
        }

        db.Bitacora.Add(new BitacoraModeracion
        {
            Id = Guid.CreateVersion7(),
            EntidadTipo = ReglasModeracion.EntidadVacante,
            EntidadId = vacante.Id,
            AdministradorId = adminId,
            Accion = ReglasModeracion.AccionAprobada,
            Motivo = motivoFinal,
            Fecha = ahoraUtc
        });

        await db.SaveChangesAsync(ct);

        return Ok(new ResultadoModeracionVacanteDto(
            vacante.Id,
            vacante.Estado,
            ReglasModeracion.AccionAprobada,
            motivoFinal,
            vacante.VersionEvento));
    }

    /// <summary>
    /// HU-08.03 c2-c3: rechaza/cierra una vacante reportada o publicada con motivo obligatorio,
    /// guarda en bitacora_moderacion y publica VacanteCerrada (CausasCierre.Moderacion) + VacanteModerada.
    /// </summary>
    [HttpPost("{id:guid}/rechazar")]
    public async Task<IActionResult> Rechazar(
        Guid id,
        [FromBody] DecisionModeracionVacanteSolicitud? s,
        CancellationToken ct)
    {
        if (!TieneRol("Administrador") || UsuarioId() is not { } adminId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Solo un administrador puede moderar vacantes.");
        }

        if (ReglasModeracion.ValidarMotivo(s?.Motivo) is { } errorMotivo)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["motivo"] = [errorMotivo]
            }));
        }

        if (servicios.GetService<IPublishEndpoint>() is not { } bus)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Mensajeria no configurada.");
        }

        var vacante = await db.Vacantes.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vacante is null)
        {
            return NotFound();
        }

        if (!ReglasModeracion.PuedeRechazarVacante(vacante.Estado))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: $"No se puede rechazar una vacante en estado '{vacante.Estado}'.");
        }

        var motivoFinal = s!.Motivo!.Trim();
        var ahora = reloj.GetUtcNow();
        ahora = new DateTimeOffset(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);

        vacante.Estado = "Cerrada";
        vacante.VersionEvento++;

        db.Bitacora.Add(new BitacoraModeracion
        {
            Id = Guid.CreateVersion7(),
            EntidadTipo = ReglasModeracion.EntidadVacante,
            EntidadId = vacante.Id,
            AdministradorId = adminId,
            Accion = ReglasModeracion.AccionRechazada,
            Motivo = motivoFinal,
            Fecha = ahora.UtcDateTime
        });

        await bus.Publish(new VacanteCerrada(
            Guid.CreateVersion7(),
            ahora,
            vacante.Id,
            vacante.EmpresaId,
            vacante.Titulo,
            CausasCierre.Moderacion,
            ahora,
            vacante.VersionEvento), ct);

        await bus.Publish(new VacanteModerada(
            Guid.CreateVersion7(),
            ahora,
            vacante.Id,
            vacante.EmpresaId,
            vacante.ReclutadorId,
            vacante.Titulo,
            ReglasModeracion.AccionRechazada,
            motivoFinal), ct);

        await db.SaveChangesAsync(ct);

        return Ok(new ResultadoModeracionVacanteDto(
            vacante.Id,
            vacante.Estado,
            ReglasModeracion.AccionRechazada,
            motivoFinal,
            vacante.VersionEvento));
    }

    private Guid? UsuarioId() =>
        Guid.TryParse(User.FindFirstValue("sub"), out var id) && id != Guid.Empty ? id : null;

    private bool TieneRol(string rol) =>
        string.Equals(User.FindFirstValue("role"), rol, StringComparison.OrdinalIgnoreCase);

    private static string NombreNivel(byte nivel) => nivel switch
    {
        1 => Niveles.Basico,
        2 => Niveles.Intermedio,
        3 => Niveles.Avanzado,
        _ => throw new ArgumentOutOfRangeException(nameof(nivel))
    };
}