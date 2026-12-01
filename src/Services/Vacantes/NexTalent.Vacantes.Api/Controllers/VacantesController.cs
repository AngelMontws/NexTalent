using System.Security.Claims;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Vacantes.Domain;
using NexTalent.Vacantes.Infrastructure.Persistence;
using NexTalent.Vacantes.Infrastructure.Persistence.Entities;

namespace NexTalent.Vacantes.Api.Controllers;

public sealed record HabilidadSolicitud(Guid HabilidadId, byte Nivel, bool EsRequerida);

public sealed record CrearVacanteSolicitud(
    string? Titulo,
    string? Descripcion,
    string? Actividades,
    string? Beneficios,
    decimal? SalarioMin,
    decimal? SalarioMax,
    string? TipoSalario,
    string? Modalidad,
    string? Jornada,
    string? Ubicacion,
    List<HabilidadSolicitud>? Habilidades);

public sealed record ReportarVacanteSolicitud(string? MotivoTipo, string? Detalle);

public sealed record ReporteVacanteDto(
    Guid Id,
    Guid VacanteId,
    string MotivoTipo,
    bool OcultaPorReportes,
    string Mensaje);

public sealed record HabilidadVacanteDto(Guid HabilidadId, string Nombre, string Nivel, bool EsRequerida);

public sealed record ResultadoBusquedaVacantes(
    int Pagina,
    int TamanoPagina,
    int Total,
    IReadOnlyList<TarjetaVacanteDto> Items,
    ConteosFiltrosVacantesDto? Filtros = null);

public sealed record HabilidadDetalleDto(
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
    IReadOnlyList<HabilidadDetalleDto> Habilidades,
    string? SitioWeb = null,
    string Estado = "Publicada");

public sealed record VacanteDto(
    Guid Id,
    Guid EmpresaId,
    string NombreEmpresa,
    Guid ReclutadorId,
    string Titulo,
    string Descripcion,
    string? Actividades,
    string? Beneficios,
    decimal SalarioMin,
    decimal SalarioMax,
    string TipoSalario,
    string Modalidad,
    string Jornada,
    string Ubicacion,
    string Estado,
    DateTimeOffset? PublicadaEn,
    DateTimeOffset? ExpiraEn,
    IReadOnlyList<HabilidadVacanteDto> Habilidades);

/// <summary>Por el gateway: /api/vacantes/**.</summary>
[ApiController]
[Route("vacantes")]
public sealed class VacantesController(
    VacantesDbContext db, TimeProvider reloj, IServiceProvider servicios) : ControllerBase
{
    private const int MaxHabilidades = 15;
    private const int VigenciaDias = 30;
    private const int LlaveDuplicada = 2601;
    private const int RestriccionUnica = 2627;

    private static readonly string[] Modalidades = ["Presencial", "Hibrido", "Remoto"];
    private static readonly string[] TiposSalario = [Contracts.TiposSalario.Bruto, Contracts.TiposSalario.Neto];

    /// <summary>RN-02, HU-03.01 y HU-03.02. Publica la vacante y emite VacantePublicada por Outbox.</summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Crear(CrearVacanteSolicitud s, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var reclutadorId) || reclutadorId == Guid.Empty)
        {
            return Unauthorized();
        }

        var permiso = ReglasPublicacionVacante.ValidarClaims(
            User.FindFirstValue("role"),
            User.FindFirstValue("empresa_id"),
            User.FindFirstValue("reclutador_aprobado"),
            out var empresaId);

        if (permiso == ResultadoPermisoPublicacion.SinPermisoRolOEmpresa)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (permiso == ResultadoPermisoPublicacion.ReclutadorNoAprobado)
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Tu cuenta de reclutador aun no esta aprobada por tu empresa: no puedes publicar.");
        }

        var errores = Validar(s, out var modalidad, out var tipoSalario);
        if (errores.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(
                errores.ToDictionary(e => e.Key, e => e.Value.ToArray())));
        }

        if (servicios.GetService<IPublishEndpoint>() is not { } bus)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Mensajeria no configurada.");
        }

        var empresa = await db.Empresas.FirstOrDefaultAsync(e => e.EmpresaId == empresaId, ct);
        if (empresa is not { Verificada: true })
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "Tu empresa aun no esta verificada: no puedes publicar.");
        }

        var solicitadas = s.Habilidades!;
        var ids = solicitadas.Select(h => h.HabilidadId).ToList();
        var catalogo = await db.Habilidades.AsNoTracking()
            .Where(h => ids.Contains(h.Id) && h.EstadoAprobacion == "Aprobada")
            .ToDictionaryAsync(h => h.Id, h => h.Nombre, ct);
        if (catalogo.Count != ids.Count)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["habilidades"] =
                [
                    "Hay habilidades que no existen o no estan aprobadas: "
                    + string.Join(", ", ids.Where(i => !catalogo.ContainsKey(i)))
                ]
            }));
        }

        var ahora = reloj.GetUtcNow();
        ahora = new DateTimeOffset(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
        var expira = ahora.AddDays(VigenciaDias);

        var vacante = new Vacante
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = empresaId,
            ReclutadorId = reclutadorId,
            Titulo = s.Titulo!.Trim(),
            Descripcion = s.Descripcion!.Trim(),
            Actividades = Limpio(s.Actividades),
            Beneficios = Limpio(s.Beneficios),
            SalarioMin = s.SalarioMin!.Value,
            SalarioMax = s.SalarioMax!.Value,
            TipoSalario = tipoSalario,
            Modalidad = modalidad,
            Jornada = s.Jornada!.Trim(),
            Ubicacion = s.Ubicacion!.Trim(),
            Estado = "Publicada",
            PublicadaEn = ahora.UtcDateTime,
            ExpiraEn = expira.UtcDateTime,
            Recordatorio27dEnviado = false,
            VersionEvento = 1,
            CreadaEn = ahora.UtcDateTime,
            Habilidades = [.. solicitadas.Select(h => new VacanteHabilidad
            {
                HabilidadId = h.HabilidadId,
                Nivel = h.Nivel,
                EsRequerida = h.EsRequerida
            })]
        };
        db.Vacantes.Add(vacante);

        await bus.Publish(new VacantePublicada(
            Guid.CreateVersion7(),
            ahora,
            vacante.Id,
            empresaId,
            empresa.Nombre,
            vacante.Titulo,
            reclutadorId,
            vacante.SalarioMin,
            vacante.SalarioMax,
            vacante.TipoSalario,
            ahora,
            expira,
            [.. solicitadas.Select(h => new HabilidadDeVacante(h.HabilidadId, NombreNivel(h.Nivel), h.EsRequerida))],
            vacante.VersionEvento), ct);

        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Detalle), new { id = vacante.Id }, Mapear(vacante, empresa.Nombre, catalogo));
    }

    /// <summary>
    /// EP-04. Filtros: texto, salarioMin, modalidad, ubicacion, jornada, pagina, tamanoPagina (max. 50).
    /// habilidades se repite por habilidad, con formato "guid" o "guid:nivelMinimo" (nivel 1 a 3).
    /// </summary>
    /// <summary>
    /// EP-04 (HU-04.01 y HU-04.02). Filtros: texto, salarioMin, modalidad, ubicacion, jornada, pagina, tamanoPagina (max. 50).
    /// habilidades se repite por habilidad, con formato "guid" o "guid:nivelMinimo" (nivel 1 a 3).
    /// Incluye conteos por opcion de filtro en la propiedad Filtros.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Buscar(
        [FromQuery] string? texto,
        [FromQuery] decimal? salarioMin,
        [FromQuery] string? modalidad,
        [FromQuery] string? ubicacion,
        [FromQuery] string? jornada,
        [FromQuery] string[]? habilidades,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = ReglasBusquedaVacantes.TamanoPaginaPorDefecto,
        CancellationToken ct = default)
    {
        if (servicios.GetService<BuscadorVacantesDapper>() is not { } buscador)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        if (!TryConstruirFiltro(texto, salarioMin, modalidad, ubicacion, jornada, habilidades, pagina, tamanoPagina,
                out var filtro, out var error))
        {
            return error!;
        }

        var tareaFilas = buscador.BuscarAsync(filtro!, ct);
        var tareaConteos = buscador.ContarFiltrosAsync(filtro!, ct);
        await Task.WhenAll(tareaFilas, tareaConteos);

        var filas = tareaFilas.Result;
        var conteos = tareaConteos.Result;

        return Ok(new ResultadoBusquedaVacantes(
            filtro!.Pagina,
            filtro.TamanoPagina,
            filas.Count > 0 ? filas[0].TotalResultados : 0,
            filas,
            conteos));
    }

    /// <summary>HU-04.02 c1: devuelve unicamente los conteos por opcion de filtro para los criterios activos.</summary>
    [HttpGet("filtros")]
    [AllowAnonymous]
    public async Task<IActionResult> ContarFiltros(
        [FromQuery] string? texto,
        [FromQuery] decimal? salarioMin,
        [FromQuery] string? modalidad,
        [FromQuery] string? ubicacion,
        [FromQuery] string? jornada,
        [FromQuery] string[]? habilidades,
        CancellationToken ct = default)
    {
        if (servicios.GetService<BuscadorVacantesDapper>() is not { } buscador)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Base de datos no configurada.");
        }

        if (!TryConstruirFiltro(texto, salarioMin, modalidad, ubicacion, jornada, habilidades, 1,
                ReglasBusquedaVacantes.TamanoPaginaPorDefecto, out var filtro, out var error))
        {
            return error!;
        }

        return Ok(await buscador.ContarFiltrosAsync(filtro!, ct));
    }
    /// <summary>REC-01 y REC-19: vacantes de la empresa del reclutador (incluye cerradas y caducadas para volver a publicar).</summary>
    [HttpGet("mias")]
    [Authorize]
    public async Task<IActionResult> Mias(CancellationToken ct)
    {
        if (!string.Equals(User.FindFirstValue("role"), "Reclutador", StringComparison.OrdinalIgnoreCase)
            || !Guid.TryParse(User.FindFirstValue("empresa_id"), out var empresaId)
            || empresaId == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        var vacantes = await db.Vacantes.AsNoTracking()
            .Where(v => v.EmpresaId == empresaId && v.Estado != "Borrador")
            .OrderByDescending(v => v.PublicadaEn ?? v.CreadaEn)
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
                    .Select(h => new HabilidadDetalleDto(
                        h.HabilidadId,
                        h.Habilidad.Nombre,
                        h.Habilidad.Categoria,
                        h.Nivel == 1 ? "Basico" : h.Nivel == 2 ? "Intermedio" : "Avanzado",
                        h.EsRequerida))
                    .ToList(),
                v.Empresa.SitioWeb,
                v.Estado))
            .ToListAsync(ct);

        return Ok(vacantes);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> Detalle(Guid id, CancellationToken ct)
    {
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
                    .Select(h => new HabilidadDetalleDto(
                        h.HabilidadId,
                        h.Habilidad.Nombre,
                        h.Habilidad.Categoria,
                        h.Nivel == 1 ? "Basico" : h.Nivel == 2 ? "Intermedio" : "Avanzado",
                        h.EsRequerida))
                    .ToList(),
                v.Empresa.SitioWeb,
                v.Estado))
            .FirstOrDefaultAsync(ct);

        return vacante is null ? NotFound() : Ok(vacante);
    }

    /// <summary>
    /// HU-08.02: cualquier usuario con sesion (Candidato o Reclutador) reporta una vacante sospechosa.
    /// Al llegar a 3 reportes de usuarios distintos, la vacante pasa a OcultaPorReportes sin publicar VacanteCerrada.
    /// </summary>
    [HttpPost("{id:guid}/reportes")]
    [Authorize]
    public async Task<IActionResult> Reportar(Guid id, ReportarVacanteSolicitud s, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var usuarioId) || usuarioId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (!ReglasReporteVacante.PuedeReportarRol(User.FindFirstValue("role")))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        var errores = new Dictionary<string, string[]>();
        var motivo = ReglasReporteVacante.NormalizarMotivo(s.MotivoTipo);
        if (motivo is null)
        {
            errores["motivoTipo"] = ["Elige PideDinero, VacanteFalsa, Discriminatoria u Otro."];
        }

        if (ReglasReporteVacante.ValidarDetalle(s.Detalle) is { } errorDetalle)
        {
            errores["detalle"] = [errorDetalle];
        }

        if (errores.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errores));
        }

        var vacante = await db.Vacantes.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vacante is null || vacante.Estado == "Borrador")
        {
            return NotFound();
        }

        if (await db.Reportes.AsNoTracking().AnyAsync(r => r.VacanteId == id && r.UsuarioId == usuarioId, ct))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Ya reportaste esta vacante; ya esta en revision.");
        }

        if (vacante.Estado != ReglasReporteVacante.EstadoPublicada)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Esta vacante ya se encuentra en revision o no esta publicada.");
        }

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var reporte = new ReporteVacante
        {
            Id = Guid.CreateVersion7(),
            VacanteId = id,
            UsuarioId = usuarioId,
            MotivoTipo = motivo!,
            Detalle = Limpio(s.Detalle),
            Fecha = ahora
        };

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        db.Reportes.Add(reporte);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: LlaveDuplicada or RestriccionUnica })
        {
            await transaccion.RollbackAsync(ct);
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Ya reportaste esta vacante; ya esta en revision.");
        }

        var totalReportes = await db.Reportes.CountAsync(r => r.VacanteId == id, ct);
        var oculta = false;
        if (ReglasReporteVacante.DebeOcultarPorReportes(vacante.Estado, totalReportes))
        {
            vacante.Estado = ReglasReporteVacante.EstadoOcultaPorReportes;
            await db.SaveChangesAsync(ct);
            oculta = true;
        }

        await transaccion.CommitAsync(ct);

        return StatusCode(StatusCodes.Status201Created, new ReporteVacanteDto(
            reporte.Id,
            id,
            reporte.MotivoTipo,
            oculta,
            "Reporte registrado. Gracias por ayudarnos a mantener la plataforma segura."));
    }

    /// <summary>HU-03.03 c3: extiende expira_en + 30 dias, reinicia el aviso y publica VacantePublicada.</summary>
    [HttpPost("{id:guid}/renovar")]
    [Authorize]
    public async Task<IActionResult> Renovar(Guid id, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var reclutadorId) || reclutadorId == Guid.Empty)
        {
            return Unauthorized();
        }

        var permiso = ReglasPublicacionVacante.ValidarClaims(
            User.FindFirstValue("role"),
            User.FindFirstValue("empresa_id"),
            User.FindFirstValue("reclutador_aprobado"),
            out var empresaId);

        if (permiso == ResultadoPermisoPublicacion.SinPermisoRolOEmpresa)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (permiso == ResultadoPermisoPublicacion.ReclutadorNoAprobado)
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Tu cuenta de reclutador aun no esta aprobada por tu empresa.");
        }

        if (servicios.GetService<IPublishEndpoint>() is not { } bus)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Mensajeria no configurada.");
        }

        var vacante = await db.Vacantes
            .Include(v => v.Empresa)
            .Include(v => v.Habilidades)
                .ThenInclude(h => h.Habilidad)
            .FirstOrDefaultAsync(v => v.Id == id, ct);

        if (vacante is null)
        {
            return NotFound();
        }

        if (vacante.EmpresaId != empresaId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Esta vacante pertenece a otra empresa.");
        }

        if (!vacante.Empresa.Verificada)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "Tu empresa aun no esta verificada: no puedes renovar vacantes.");
        }

        if (!ReglasVigenciaVacante.PuedeRenovar(vacante.Estado))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: $"No se puede renovar una vacante en estado '{vacante.Estado}'.");
        }

        var ahora = reloj.GetUtcNow();
        ahora = new DateTimeOffset(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
        var nuevaExpiracionUtc = ReglasVigenciaVacante.CalcularNuevaExpiracion(vacante.ExpiraEn, ahora.UtcDateTime);

        vacante.Estado = "Publicada";
        vacante.PublicadaEn ??= ahora.UtcDateTime;
        vacante.ExpiraEn = nuevaExpiracionUtc;
        vacante.Recordatorio27dEnviado = false;
        vacante.VersionEvento++;

        var publicadaDto = new DateTimeOffset(DateTime.SpecifyKind(vacante.PublicadaEn.Value, DateTimeKind.Utc));
        var expiraDto = new DateTimeOffset(DateTime.SpecifyKind(nuevaExpiracionUtc, DateTimeKind.Utc));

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

        await db.SaveChangesAsync(ct);

        var catalogo = vacante.Habilidades.ToDictionary(h => h.HabilidadId, h => h.Habilidad.Nombre);
        return Ok(Mapear(vacante, vacante.Empresa.Nombre, catalogo));
    }

    /// <summary>HU-03.03: cierre manual de vacante; publica VacanteCerrada con Causa = Manual.</summary>
    [HttpPost("{id:guid}/cerrar")]
    [Authorize]
    public async Task<IActionResult> Cerrar(Guid id, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var reclutadorId) || reclutadorId == Guid.Empty)
        {
            return Unauthorized();
        }

        var permiso = ReglasPublicacionVacante.ValidarClaims(
            User.FindFirstValue("role"),
            User.FindFirstValue("empresa_id"),
            User.FindFirstValue("reclutador_aprobado"),
            out var empresaId);

        if (permiso == ResultadoPermisoPublicacion.SinPermisoRolOEmpresa)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "No tienes permiso para esta accion.");
        }

        if (permiso == ResultadoPermisoPublicacion.ReclutadorNoAprobado)
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Tu cuenta de reclutador aun no esta aprobada por tu empresa.");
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

        if (vacante.EmpresaId != empresaId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Esta vacante pertenece a otra empresa.");
        }

        if (!ReglasVigenciaVacante.PuedeCerrar(vacante.Estado))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: $"La vacante ya se encuentra en estado '{vacante.Estado}'.");
        }

        var ahora = reloj.GetUtcNow();
        ahora = new DateTimeOffset(ahora.Ticks - (ahora.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);

        vacante.Estado = "Cerrada";
        vacante.VersionEvento++;

        await bus.Publish(new VacanteCerrada(
            Guid.CreateVersion7(),
            ahora,
            vacante.Id,
            vacante.EmpresaId,
            vacante.Titulo,
            CausasCierre.Manual,
            ahora,
            vacante.VersionEvento), ct);

        await db.SaveChangesAsync(ct);

        return Ok(new { vacante.Id, vacante.Estado, vacante.VersionEvento });
    }

    private bool TryConstruirFiltro(
        string? texto,
        decimal? salarioMin,
        string? modalidad,
        string? ubicacion,
        string? jornada,
        string[]? habilidades,
        int pagina,
        int tamanoPagina,
        out FiltroBusquedaVacantes? filtro,
        out IActionResult? error)
    {
        filtro = null;
        error = null;

        if (!ReglasBusquedaVacantes.EsSalarioMinimoValido(salarioMin))
        {
            error = Problem(statusCode: StatusCodes.Status400BadRequest, title: "salarioMin debe ser mayor a 0.");
            return false;
        }

        if (!ReglasBusquedaVacantes.TryNormalizarModalidad(modalidad, out var modalidadCanonica))
        {
            error = Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "modalidad debe ser Presencial, Hibrido o Remoto.");
            return false;
        }

        if (!ReglasBusquedaVacantes.TryLeerHabilidades(habilidades, out var filtrosHabilidad))
        {
            error = Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "habilidades debe tener formato 'guid' o 'guid:nivel' (nivel 1 a 3).");
            return false;
        }

        filtro = new FiltroBusquedaVacantes(
            texto,
            salarioMin,
            modalidadCanonica,
            ubicacion,
            jornada,
            [.. filtrosHabilidad.Select(h => new FiltroHabilidad(h.HabilidadId, h.NivelMinimo))],
            ReglasBusquedaVacantes.NormalizarPagina(pagina),
            ReglasBusquedaVacantes.NormalizarTamanoPagina(tamanoPagina));

        return true;
    }

    private static Dictionary<string, List<string>> Validar(
        CrearVacanteSolicitud s, out string modalidad, out string tipoSalario)
    {
        var e = new Dictionary<string, List<string>>();
        void Error(string campo, string mensaje) =>
            (e.TryGetValue(campo, out var l) ? l : e[campo] = []).Add(mensaje);

        modalidad = "";
        tipoSalario = "";

        if (string.IsNullOrWhiteSpace(s.Titulo)) Error("titulo", "El titulo es obligatorio.");
        else if (s.Titulo.Trim().Length > 150) Error("titulo", "El titulo admite hasta 150 caracteres.");

        if (string.IsNullOrWhiteSpace(s.Descripcion)) Error("descripcion", "La descripcion es obligatoria.");

        if (s.Actividades?.Trim().Length > 2000) Error("actividades", "Admite hasta 2000 caracteres.");
        if (s.Beneficios?.Trim().Length > 2000) Error("beneficios", "Admite hasta 2000 caracteres.");

        if (s.SalarioMin is null || s.SalarioMin <= 0) Error("salarioMin", "El salario minimo es obligatorio y mayor a 0.");
        if (s.SalarioMax is null) Error("salarioMax", "El salario maximo es obligatorio.");
        else if (s.SalarioMin is not null && s.SalarioMax < s.SalarioMin)
            Error("salarioMax", "El maximo debe ser igual o mayor al minimo.");
        if (s.SalarioMin > 9_999_999_999m || s.SalarioMax > 9_999_999_999m)
            Error("salarioMax", "El monto excede el limite permitido.");

        var tipo = TiposSalario.FirstOrDefault(t => string.Equals(t, s.TipoSalario?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (tipo is null) Error("tipoSalario", "Indica Bruto o Neto.");
        else tipoSalario = tipo;

        var mod = Modalidades.FirstOrDefault(m => string.Equals(m, s.Modalidad?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (mod is null) Error("modalidad", "Indica Presencial, Hibrido o Remoto.");
        else modalidad = mod;

        if (string.IsNullOrWhiteSpace(s.Jornada)) Error("jornada", "La jornada es obligatoria.");
        else if (s.Jornada.Trim().Length > 30) Error("jornada", "La jornada admite hasta 30 caracteres.");

        if (string.IsNullOrWhiteSpace(s.Ubicacion)) Error("ubicacion", "La ubicacion es obligatoria.");
        else if (s.Ubicacion.Trim().Length > 120) Error("ubicacion", "La ubicacion admite hasta 120 caracteres.");

        var hs = s.Habilidades;
        if (hs is null || hs.Count == 0) Error("habilidades", "Agrega al menos 1 habilidad requerida.");
        else
        {
            if (hs.Count > MaxHabilidades) Error("habilidades", $"Maximo {MaxHabilidades} habilidades.");
            if (!hs.Any(h => h.EsRequerida)) Error("habilidades", "Agrega al menos 1 habilidad requerida.");
            if (hs.Any(h => h.HabilidadId == Guid.Empty)) Error("habilidades", "Hay una habilidad sin identificador.");
            if (hs.Select(h => h.HabilidadId).Distinct().Count() != hs.Count) Error("habilidades", "Hay habilidades repetidas.");
            if (hs.Any(h => h.Nivel is < 1 or > 3)) Error("habilidades", "El nivel debe ser 1, 2 o 3.");
        }

        return e;
    }

    private static string NombreNivel(byte nivel) => nivel switch
    {
        1 => Niveles.Basico,
        2 => Niveles.Intermedio,
        3 => Niveles.Avanzado,
        _ => throw new ArgumentOutOfRangeException(nameof(nivel))
    };

    private static string? Limpio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static VacanteDto Mapear(Vacante v, string nombreEmpresa, IReadOnlyDictionary<Guid, string> nombres) => new(
        v.Id, v.EmpresaId, nombreEmpresa, v.ReclutadorId, v.Titulo, v.Descripcion, v.Actividades, v.Beneficios,
        v.SalarioMin, v.SalarioMax, v.TipoSalario, v.Modalidad, v.Jornada, v.Ubicacion, v.Estado,
        v.PublicadaEn is { } p ? new DateTimeOffset(DateTime.SpecifyKind(p, DateTimeKind.Utc)) : null,
        v.ExpiraEn is { } x ? new DateTimeOffset(DateTime.SpecifyKind(x, DateTimeKind.Utc)) : null,
        [.. v.Habilidades.Select(h => new HabilidadVacanteDto(
            h.HabilidadId, nombres.GetValueOrDefault(h.HabilidadId, ""), NombreNivel(h.Nivel), h.EsRequerida))]);
}