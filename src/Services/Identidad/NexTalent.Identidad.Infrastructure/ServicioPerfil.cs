using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Domain;
using NexTalent.Identidad.Infrastructure.Persistence;
using NexTalent.Identidad.Infrastructure.Persistence.Entities;

namespace NexTalent.Identidad.Infrastructure;

public sealed class ServicioPerfil(
    IdentidadDbContext db, TimeProvider reloj, IPublishEndpoint? bus = null) : IServicioPerfil
{
    public async Task<PerfilCandidatoDto> ActualizarAsync(
        Guid usuarioId, ActualizarPerfilRequest solicitud, CancellationToken ct)
    {
        var validacion = ValidadorPerfil.Validar(solicitud);
        if (validacion.Datos is not { } datos)
        {
            throw new PerfilInvalidoException(validacion.Errores);
        }

        if (bus is null)
        {
            throw new MensajeriaNoDisponibleException();
        }

        var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == usuarioId, ct)
            ?? throw new PerfilNoEncontradoException();

        var candidato = await db.Candidatos.Include(c => c.Habilidades)
            .FirstOrDefaultAsync(c => c.UsuarioId == usuarioId, ct);
        if (candidato is null)
        {
            candidato = new Candidato { UsuarioId = usuarioId };
            db.Candidatos.Add(candidato);
        }

        candidato.Nombres = datos.Nombres;
        candidato.ApellidoPaterno = datos.ApellidoPaterno;
        candidato.ApellidoMaterno = datos.ApellidoMaterno;
        candidato.Edad = datos.Edad;
        candidato.Ocupacion = datos.Ocupacion;
        candidato.Ubicacion = datos.Ubicacion;
        candidato.SalarioEsperado = datos.SalarioEsperado;
        candidato.ModalidadPreferida = datos.Modalidad;

        if (datos.Sensibles is { } d)
        {
            candidato.Curp = d.Curp;
            candidato.Calle = d.Calle;
            candidato.NumeroExterior = d.NumeroExterior;
            candidato.Colonia = d.Colonia;
            candidato.MunicipioAlcaldia = d.MunicipioAlcaldia;
            candidato.EstadoMx = d.EstadoMx;
            candidato.CodigoPostal = d.CodigoPostal;
        }

        var destino = datos.Habilidades.ToDictionary(h => h.HabilidadId, h => h.Nivel);
        foreach (var existente in candidato.Habilidades.ToList())
        {
            if (destino.Remove(existente.HabilidadId, out var nivel))
            {
                existente.Nivel = nivel;
            }
            else
            {
                db.CandidatoHabilidades.Remove(existente);
            }
        }

        foreach (var (habilidadId, nivel) in destino)
        {
            candidato.Habilidades.Add(new CandidatoHabilidad
            {
                CandidatoId = usuarioId, HabilidadId = habilidadId, Nivel = nivel
            });
        }

        var tieneNombre = !string.IsNullOrWhiteSpace(candidato.Nombres)
            && !string.IsNullOrWhiteSpace(candidato.ApellidoPaterno);
        var tieneContacto = !string.IsNullOrWhiteSpace(usuario.Email)
            || !string.IsNullOrWhiteSpace(usuario.TelefonoWhatsapp);

        candidato.CompletitudPct = ReglasCompletitudPerfil.Calcular(
            tieneNombre,
            tieneContacto,
            candidato.Ocupacion,
            candidato.Ubicacion,
            candidato.SalarioEsperado,
            candidato.ModalidadPreferida,
            datos.Habilidades.Count);

        candidato.VersionPerfil++;

        await bus.Publish(new PerfilHabilidadesActualizado(
            Guid.NewGuid(),
            reloj.GetUtcNow(),
            usuarioId,
            [.. datos.Habilidades.Select(h => new HabilidadDePerfil(h.HabilidadId, NombreNivel(h.Nivel)))],
            tieneNombre,
            tieneContacto,
            candidato.VersionPerfil,
            usuario.EmailVerificado), ct);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new PerfilConflictoException();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 } sql && sql.Message.Contains("UQ_Candidato_Curp"))
        {
            // Indice unico filtrado de la CURP: otra cuenta ya la registro.
            throw new PerfilInvalidoException(new Dictionary<string, string[]>
            {
                ["curp"] = ["Esta CURP ya esta registrada en otra cuenta."]
            });
        }

        return Mapear(candidato, true, usuario.EmailVerificado);
    }

    public async Task<PerfilCandidatoDto> ObtenerAsync(Guid candidatoId, bool incluirSensibles, CancellationToken ct)
    {
        var candidato = await db.Candidatos.AsNoTracking().Include(c => c.Habilidades)
            .FirstOrDefaultAsync(c => c.UsuarioId == candidatoId, ct)
            ?? throw new PerfilNoEncontradoException();
        var emailVerificado = await db.Usuarios.AsNoTracking()
            .Where(u => u.Id == candidatoId)
            .Select(u => u.EmailVerificado)
            .FirstOrDefaultAsync(ct);

        return Mapear(candidato, incluirSensibles, emailVerificado);
    }

    private static PerfilCandidatoDto Mapear(Candidato c, bool sensibles, bool emailVerificado) => new(
        c.UsuarioId, c.Nombres, c.ApellidoPaterno, c.ApellidoMaterno, c.Edad, c.Ocupacion, c.Ubicacion,
        c.SalarioEsperado, c.ModalidadPreferida, c.CompletitudPct, c.VersionPerfil,
        [.. c.Habilidades.OrderBy(h => h.HabilidadId).Select(h => new HabilidadPerfilDto(h.HabilidadId, h.Nivel, NombreNivel(h.Nivel)))],
        sensibles
            ? new DatosSensiblesDto(c.Curp, c.Calle, c.NumeroExterior, c.Colonia, c.MunicipioAlcaldia, c.EstadoMx, c.CodigoPostal)
            : null,
        c.CvPerfilUrl is not null,
        emailVerificado);

    private static string NombreNivel(byte nivel) => nivel switch
    {
        1 => Niveles.Basico,
        2 => Niveles.Intermedio,
        3 => Niveles.Avanzado,
        _ => throw new ArgumentOutOfRangeException(nameof(nivel))
    };
}