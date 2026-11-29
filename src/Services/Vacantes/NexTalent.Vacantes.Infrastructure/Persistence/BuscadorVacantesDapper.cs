using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;

namespace NexTalent.Vacantes.Infrastructure.Persistence;

public sealed record FiltroHabilidad(Guid HabilidadId, byte? NivelMinimo = null);

public sealed record FiltroBusquedaVacantes(
    string? Texto = null,
    decimal? SalarioMin = null,
    string? Modalidad = null,
    string? Ubicacion = null,
    string? Jornada = null,
    IReadOnlyCollection<FiltroHabilidad>? Habilidades = null,
    int Pagina = 1,
    int TamanoPagina = 20);

public sealed record TarjetaVacanteDto(
    Guid Id,
    string Titulo,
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
    int TotalResultados);

public sealed record ConteoFiltroDto(string Valor, int Total);

public sealed record ConteoHabilidadFiltroDto(Guid HabilidadId, string Nombre, string Categoria, int Total);

public sealed record ConteoSalarioFiltroDto(decimal SalarioMinimo, int Total);

public sealed record ConteosFiltrosVacantesDto(
    IReadOnlyList<ConteoFiltroDto> Modalidades,
    IReadOnlyList<ConteoFiltroDto> Jornadas,
    IReadOnlyList<ConteoFiltroDto> Ubicaciones,
    IReadOnlyList<ConteoHabilidadFiltroDto> Habilidades,
    IReadOnlyList<ConteoSalarioFiltroDto> SalariosMinimos);

/// <summary>
/// Ejecuta vacantes.sp_BuscarVacantes y vacantes.sp_ContarFiltrosVacantes con Dapper y parametro TVP
/// vacantes.FiltroHabilidadTipo para cumplir RNF-01 (&lt; 200 ms sobre 50,000 vacantes) y HU-04.02 c1.
/// </summary>
public sealed class BuscadorVacantesDapper(string connectionString)
{
    public async Task<IReadOnlyList<TarjetaVacanteDto>> BuscarAsync(
        FiltroBusquedaVacantes filtro, CancellationToken ct)
    {
        var parametros = CrearParametros(filtro, incluirPaginacion: true);

        await using var conexion = new SqlConnection(connectionString);
        await conexion.OpenAsync(ct);

        var comando = new CommandDefinition(
            "[vacantes].[sp_BuscarVacantes]",
            parametros,
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct);

        var filas = await conexion.QueryAsync<TarjetaVacanteDto>(comando);
        return [.. filas];
    }

    public async Task<ConteosFiltrosVacantesDto> ContarFiltrosAsync(
        FiltroBusquedaVacantes filtro, CancellationToken ct)
    {
        var parametros = CrearParametros(filtro, incluirPaginacion: false);

        await using var conexion = new SqlConnection(connectionString);
        await conexion.OpenAsync(ct);

        var comando = new CommandDefinition(
            "[vacantes].[sp_ContarFiltrosVacantes]",
            parametros,
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct);

        await using var multi = await conexion.QueryMultipleAsync(comando);

        var modalidades = (await multi.ReadAsync<ConteoFiltroDto>()).ToList();
        var jornadas = (await multi.ReadAsync<ConteoFiltroDto>()).ToList();
        var ubicaciones = (await multi.ReadAsync<ConteoFiltroDto>()).ToList();
        var habilidades = (await multi.ReadAsync<ConteoHabilidadFiltroDto>()).ToList();
        var salarios = (await multi.ReadAsync<ConteoSalarioFiltroDto>()).ToList();

        return new ConteosFiltrosVacantesDto(modalidades, jornadas, ubicaciones, habilidades, salarios);
    }

    private static DynamicParameters CrearParametros(FiltroBusquedaVacantes filtro, bool incluirPaginacion)
    {
        var tablaHabilidades = new DataTable();
        tablaHabilidades.Columns.Add("habilidad_id", typeof(Guid));
        tablaHabilidades.Columns.Add("nivel_minimo", typeof(byte));

        if (filtro.Habilidades is { Count: > 0 })
        {
            foreach (var h in filtro.Habilidades.DistinctBy(x => x.HabilidadId))
            {
                tablaHabilidades.Rows.Add(h.HabilidadId, h.NivelMinimo is { } n ? n : DBNull.Value);
            }
        }

        var parametros = new DynamicParameters();
        parametros.Add("@texto", string.IsNullOrWhiteSpace(filtro.Texto) ? null : filtro.Texto.Trim(), DbType.String, size: 200);
        parametros.Add("@salario_min", filtro.SalarioMin, DbType.Decimal);
        parametros.Add("@modalidad", string.IsNullOrWhiteSpace(filtro.Modalidad) ? null : filtro.Modalidad.Trim(), DbType.AnsiString, size: 20);
        parametros.Add("@ubicacion", string.IsNullOrWhiteSpace(filtro.Ubicacion) ? null : filtro.Ubicacion.Trim(), DbType.String, size: 120);
        parametros.Add("@jornada", string.IsNullOrWhiteSpace(filtro.Jornada) ? null : filtro.Jornada.Trim(), DbType.AnsiString, size: 30);
        parametros.Add("@habilidades", tablaHabilidades.AsTableValuedParameter("[vacantes].[FiltroHabilidadTipo]"));

        if (incluirPaginacion)
        {
            parametros.Add("@pagina", Math.Max(1, filtro.Pagina), DbType.Int32);
            parametros.Add("@tamano_pagina", Math.Clamp(filtro.TamanoPagina, 1, 50), DbType.Int32);
        }

        return parametros;
    }
}