using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexTalent.Contracts;
using NexTalent.Identidad.Application.Auth;
using NexTalent.Identidad.Infrastructure.Persistence;
using NexTalent.Identidad.Infrastructure.Persistence.Entities;

namespace NexTalent.Identidad.Infrastructure.Auth;

public enum ResultadoVerificacionCorreo
{
    Verificado,
    Invalido,
    Expirado,
    YaUsado
}

/// <summary>
/// HU-01.01 criterio 3: genera tokens de verificación de correo (24 h), emite VerificacionCorreoSolicitada
/// vía Outbox y valida/consume el token en GET /auth/verificar.
/// </summary>
public sealed class ServicioVerificacionCorreo(
    IdentidadDbContext db,
    TimeProvider reloj,
    ILogger<ServicioVerificacionCorreo> log,
    IPublishEndpoint? bus = null)
{
    /// <summary>
    /// Agrega el token al DbContext y publica VerificacionCorreoSolicitada en la Outbox sin llamar SaveChangesAsync.
    /// Pensado para usarse dentro de la misma transacción que el registro.
    /// </summary>
    public async Task PrepararEmisionAsync(Guid usuarioId, string email, DateTimeOffset ahora, CancellationToken ct)
    {
        var tokenPlano = ReglasVerificacionCorreo.GenerarTokenPlano();
        var expiraEn = ahora.Add(ReglasVerificacionCorreo.Vigencia);

        db.TokensVerificacionCorreo.Add(new TokenVerificacionCorreo
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuarioId,
            TokenHash = ReglasVerificacionCorreo.HashearToken(tokenPlano),
            ExpiraEn = expiraEn.UtcDateTime,
            CreadoEn = ahora.UtcDateTime
        });

        if (bus is null)
        {
            log.LogWarning(
                "Token de verificacion generado para usuario {UsuarioId}; sin RabbitMQ no se envia el correo.",
                usuarioId);
            return;
        }

        await bus.Publish(new VerificacionCorreoSolicitada(
            Guid.CreateVersion7(),
            ahora,
            usuarioId,
            email,
            tokenPlano,
            expiraEn), ct);
    }

    /// <summary>Reenvía la verificación si el correo existe y aún no está verificado.</summary>
    public async Task SolicitarReenvioAsync(string email, CancellationToken ct)
    {
        var emailNormalizado = email.Trim().ToLowerInvariant();
        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.Email == emailNormalizado, ct);

        if (usuario is null || usuario.EmailVerificado)
        {
            return;
        }

        var ahora = reloj.GetUtcNow();
        await db.TokensVerificacionCorreo
            .Where(t => t.UsuarioId == usuario.Id && t.UsadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEn, ahora.UtcDateTime), ct);

        await PrepararEmisionAsync(usuario.Id, usuario.Email, ahora, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ResultadoVerificacionCorreo> VerificarAsync(string? tokenPlano, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(tokenPlano))
        {
            return ResultadoVerificacionCorreo.Invalido;
        }

        var hash = ReglasVerificacionCorreo.HashearToken(tokenPlano);
        var registro = await db.TokensVerificacionCorreo
            .Include(t => t.Usuario)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (registro is null)
        {
            return ResultadoVerificacionCorreo.Invalido;
        }

        var ahora = reloj.GetUtcNow();
        var ahoraUtc = ahora.UtcDateTime;
        var estado = ReglasVerificacionCorreo.Evaluar(registro.UsadoEn, registro.ExpiraEn, ahoraUtc);
        if (estado == EstadoTokenVerificacion.YaUsado)
        {
            return ResultadoVerificacionCorreo.YaUsado;
        }

        if (estado == EstadoTokenVerificacion.Expirado)
        {
            return ResultadoVerificacionCorreo.Expirado;
        }

        registro.UsadoEn = ahoraUtc;
        registro.Usuario.EmailVerificado = true;

        if (bus is not null)
        {
            await bus.Publish(new CorreoVerificado(
                Guid.CreateVersion7(),
                ahora,
                registro.Usuario.Id,
                registro.Usuario.Email), ct);
        }

        await db.SaveChangesAsync(ct);

        return ResultadoVerificacionCorreo.Verificado;
    }
}