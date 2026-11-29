using Microsoft.EntityFrameworkCore;
using NexTalent.Identidad.Infrastructure.Persistence;

namespace NexTalent.Identidad.Infrastructure;

/// <summary>
/// HU-02.02: guarda el CV (PDF) del candidato en disco y registra la ruta relativa en candidato.cv_perfil_url.
/// En Docker la carpeta es un volumen (identidad-archivos); el nombre del archivo es el id del candidato, nunca el que sube la persona.
/// </summary>
public sealed class AlmacenCv(IdentidadDbContext db, string carpeta)
{
    private string Ruta(Guid candidatoId) => Path.Combine(carpeta, $"{candidatoId:N}.pdf");

    /// <returns>false si la persona no tiene perfil de candidato.</returns>
    public async Task<bool> GuardarAsync(Guid candidatoId, Stream contenido, CancellationToken ct)
    {
        var candidato = await db.Candidatos.FirstOrDefaultAsync(c => c.UsuarioId == candidatoId, ct);
        if (candidato is null)
        {
            return false;
        }

        Directory.CreateDirectory(carpeta);
        var temporal = Ruta(candidatoId) + ".tmp";
        await using (var archivo = File.Create(temporal))
        {
            await contenido.CopyToAsync(archivo, ct);
        }

        // Reemplazo atómico: nunca queda un CV a medio escribir.
        File.Move(temporal, Ruta(candidatoId), overwrite: true);
        candidato.CvPerfilUrl = $"cv/{candidatoId:N}.pdf";
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Stream?> AbrirAsync(Guid candidatoId, CancellationToken ct)
    {
        var tiene = await db.Candidatos.AsNoTracking()
            .AnyAsync(c => c.UsuarioId == candidatoId && c.CvPerfilUrl != null, ct);
        return tiene && File.Exists(Ruta(candidatoId)) ? File.OpenRead(Ruta(candidatoId)) : null;
    }

    public async Task<bool> BorrarAsync(Guid candidatoId, CancellationToken ct)
    {
        var candidato = await db.Candidatos.FirstOrDefaultAsync(c => c.UsuarioId == candidatoId, ct);
        if (candidato?.CvPerfilUrl is null)
        {
            return false;
        }

        File.Delete(Ruta(candidatoId));
        candidato.CvPerfilUrl = null;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
