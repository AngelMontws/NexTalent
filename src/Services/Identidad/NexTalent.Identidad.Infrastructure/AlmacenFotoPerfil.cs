using Microsoft.EntityFrameworkCore;
using NexTalent.Identidad.Infrastructure.Persistence;
using NexTalent.Identidad.Infrastructure.Persistence.Entities;

namespace NexTalent.Identidad.Infrastructure;

/// <summary>Guarda la foto de perfil en identidad.foto_usuario (sirve igual para candidato y reclutador).</summary>
public sealed class AlmacenFotoPerfil(IdentidadDbContext db, TimeProvider reloj)
{
    public async Task<(byte[] Contenido, string Tipo)?> ObtenerAsync(Guid usuarioId, CancellationToken ct)
    {
        var foto = await db.Set<FotoUsuario>().AsNoTracking()
            .Where(f => f.UsuarioId == usuarioId)
            .Select(f => new { f.Contenido, f.TipoContenido })
            .FirstOrDefaultAsync(ct);
        return foto is null ? null : (foto.Contenido, foto.TipoContenido);
    }

    /// <returns>false si la cuenta no existe.</returns>
    public async Task<bool> GuardarAsync(Guid usuarioId, byte[] contenido, string tipo, CancellationToken ct)
    {
        if (!await db.Usuarios.AnyAsync(u => u.Id == usuarioId, ct))
        {
            return false;
        }

        var foto = await db.Set<FotoUsuario>().FirstOrDefaultAsync(f => f.UsuarioId == usuarioId, ct);
        if (foto is null)
        {
            foto = new FotoUsuario { UsuarioId = usuarioId };
            db.Add(foto);
        }

        foto.Contenido = contenido;
        foto.TipoContenido = tipo;
        foto.ActualizadoEn = reloj.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task BorrarAsync(Guid usuarioId, CancellationToken ct) =>
        await db.Set<FotoUsuario>().Where(f => f.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
}
