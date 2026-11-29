using MassTransit;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Infrastructure.Persistence;
using NexTalent.Identidad.Infrastructure.Persistence.Entities;

namespace NexTalent.Identidad.Infrastructure.Registro;

public sealed record SolicitudRegistroEmpresa(
    string? Rfc, string? NombreEmpresa, string? NombreContacto, string? Email, string? Password);

/// <summary>Nueva: la empresa se creó con este registro. Si ya existía, el reclutador queda pendiente de aprobación.</summary>
public sealed record EmpresaRegistrada(Guid EmpresaId, Guid UsuarioId, string Nombre, string Estado, bool Nueva);

public sealed record ResultadoRegistroEmpresa(
    EstadoRegistro Estado, EmpresaRegistrada? Empresa = null, Dictionary<string, string[]>? Errores = null);

/// <summary>Lo que ve el reclutador de su empresa (para saber si puede publicar).</summary>
public sealed record MiEmpresa(
    Guid EmpresaId, string Nombre, string Rfc, string Estado, bool Verificada, bool ReclutadorAprobado, string? Motivo);

/// <summary>Fila de la cola del administrador (HU-08.01 c1: de la más antigua a la más reciente).</summary>
public sealed record EmpresaEnCola(
    Guid EmpresaId, string Nombre, string Rfc, string Estado, DateTime CreadaEn,
    IReadOnlyList<string> Reclutadores, string? UltimoMotivo);

public enum ResultadoDecision { Hecha, NoEncontrada, YaDecidida, MotivoInvalido }

/// <summary>HU-01.02 (registro de empresa) y HU-08.01 (verificación por el administrador).</summary>
public sealed class ServicioEmpresas(
    IdentidadDbContext db, ServicioRegistro registro, TimeProvider reloj, IPublishEndpoint? bus = null)
{
    public async Task<ResultadoRegistroEmpresa> RegistrarAsync(SolicitudRegistroEmpresa s, CancellationToken ct)
    {
        var rfc = ReglasEmpresa.NormalizarRfc(s.Rfc);
        var nombreEmpresa = (s.NombreEmpresa ?? "").Trim();
        var errores = new Dictionary<string, string[]>();
        if (ReglasEmpresa.ValidarRfc(rfc) is { } errorRfc)
        {
            errores["rfc"] = [errorRfc];
        }

        if (nombreEmpresa.Length is < 2 or > ReglasEmpresa.NombreMaximo)
        {
            errores["nombreEmpresa"] = [$"La razón social es obligatoria (máximo {ReglasEmpresa.NombreMaximo} caracteres)."];
        }

        if (errores.Count > 0)
        {
            return new(EstadoRegistro.Invalido, Errores: errores);
        }

        // La empresa y el usuario se guardan juntos: si el correo ya existe, no queda una empresa huérfana.
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var existente = await db.Empresas.FirstOrDefaultAsync(e => e.Rfc == rfc, ct);
        var empresa = existente ?? new Empresa
        {
            Id = Guid.CreateVersion7(),
            Nombre = nombreEmpresa,
            Rfc = rfc,
            Verificada = false,
            EstadoVerificacion = ReglasEmpresa.Pendiente,
            CreadaEn = reloj.GetUtcNow().UtcDateTime
        };
        if (existente is null)
        {
            db.Empresas.Add(empresa);
            await db.SaveChangesAsync(ct);
        }

        var usuario = await registro.RegistrarAsync(
            new SolicitudRegistro(s.Email, s.Password, "Reclutador", s.NombreContacto, empresa.Id), ct);
        if (usuario.Estado != EstadoRegistro.Creado)
        {
            await transaccion.RollbackAsync(ct);
            return new(usuario.Estado, Errores: usuario.Errores);
        }

        // HU-01.02 c2: si la empresa ya existía, el reclutador queda pendiente; si es nueva, quien la registra es su responsable.
        if (existente is null)
        {
            var reclutador = await db.Reclutadores.FirstAsync(r => r.UsuarioId == usuario.Usuario!.Id, ct);
            reclutador.AprobadoEmpresa = true;
            await db.SaveChangesAsync(ct);
        }

        await transaccion.CommitAsync(ct);
        return new(EstadoRegistro.Creado, new EmpresaRegistrada(
            empresa.Id, usuario.Usuario!.Id, empresa.Nombre, empresa.EstadoVerificacion, existente is null));
    }

    public async Task<MiEmpresa?> MiEmpresaAsync(Guid usuarioId, CancellationToken ct)
    {
        var r = await db.Reclutadores.AsNoTracking().Include(x => x.Empresa)
            .FirstOrDefaultAsync(x => x.UsuarioId == usuarioId, ct);
        if (r is null)
        {
            return null;
        }

        var motivo = r.Empresa.EstadoVerificacion == ReglasEmpresa.Rechazada
            ? await db.BitacoraModeracionEmpresas.AsNoTracking().Where(b => b.EmpresaId == r.EmpresaId)
                .OrderByDescending(b => b.Fecha).Select(b => b.Motivo).FirstOrDefaultAsync(ct)
            : null;
        return new MiEmpresa(r.EmpresaId, r.Empresa.Nombre, r.Empresa.Rfc, r.Empresa.EstadoVerificacion,
            r.Empresa.Verificada, r.AprobadoEmpresa, motivo);
    }

    public async Task<IReadOnlyList<EmpresaEnCola>> ListarAsync(string? estado, CancellationToken ct)
    {
        var consulta = db.Empresas.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(estado))
        {
            consulta = consulta.Where(e => e.EstadoVerificacion == estado);
        }

        var empresas = await consulta.OrderBy(e => e.CreadaEn)
            .Select(e => new
            {
                e.Id, e.Nombre, e.Rfc, e.EstadoVerificacion, e.CreadaEn,
                Reclutadores = e.Reclutadores.Select(r => r.NombreContacto + " · " + r.Usuario.Email).ToList(),
                Motivo = e.Bitacora.OrderByDescending(b => b.Fecha).Select(b => b.Motivo).FirstOrDefault()
            })
            .ToListAsync(ct);
        return [.. empresas.Select(e => new EmpresaEnCola(e.Id, e.Nombre, e.Rfc, e.EstadoVerificacion, e.CreadaEn, e.Reclutadores, e.Motivo))];
    }

    /// <summary>HU-08.01: aprueba o rechaza con motivo, deja bitácora y publica EmpresaVerificada (Vacantes y correo).</summary>
    public async Task<ResultadoDecision> DecidirAsync(
        Guid administradorId, Guid empresaId, bool aprobar, string? motivo, CancellationToken ct)
    {
        if (ReglasEmpresa.ValidarMotivo(motivo) is not null)
        {
            return ResultadoDecision.MotivoInvalido;
        }

        var empresa = await db.Empresas.Include(e => e.Reclutadores).FirstOrDefaultAsync(e => e.Id == empresaId, ct);
        if (empresa is null)
        {
            return ResultadoDecision.NoEncontrada;
        }

        if (empresa.EstadoVerificacion != ReglasEmpresa.Pendiente)
        {
            return ResultadoDecision.YaDecidida;
        }

        var ahora = reloj.GetUtcNow();
        empresa.Verificada = aprobar;
        empresa.EstadoVerificacion = aprobar ? ReglasEmpresa.Aprobada : ReglasEmpresa.Rechazada;
        if (aprobar)
        {
            empresa.Reclutadores.ForEach(r => r.AprobadoEmpresa = true);
        }

        db.BitacoraModeracionEmpresas.Add(new BitacoraModeracionEmpresa
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = empresa.Id,
            AdministradorId = administradorId,
            Decision = empresa.EstadoVerificacion,
            Motivo = motivo!.Trim(),
            Fecha = ahora.UtcDateTime
        });

        if (bus is not null)
        {
            var version = await db.BitacoraModeracionEmpresas.CountAsync(b => b.EmpresaId == empresa.Id, ct) + 1;
            await bus.Publish(new EmpresaVerificada(
                Guid.CreateVersion7(), ahora, empresa.Id, empresa.Nombre, aprobar, version, motivo.Trim()), ct);
        }

        await db.SaveChangesAsync(ct);
        return ResultadoDecision.Hecha;
    }
}
