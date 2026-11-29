using MassTransit;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Domain;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Infrastructure.Mensajeria;

/// <summary>
/// HU-03.03 / RN-04: Vacantes publica VacantePorVencer 3 días antes de que caduque (día 27).
/// Se avisa al reclutador en la bandeja web y por correo para que la renueve o la cierre.
/// Idempotente por EventoId + canal: una reentrega no duplica el aviso.
/// </summary>
public sealed class VacantePorVencerConsumidor(NotificacionesDbContext db, ICorreo correo, TimeProvider reloj)
    : IConsumer<VacantePorVencer>
{
    public const string Plantilla = "VacantePorVencer";

    /// <summary>México usa UTC-6 fijo (sin horario de verano).</summary>
    private static readonly TimeSpan HoraMexico = TimeSpan.FromHours(-6);

    public Task Consume(ConsumeContext<VacantePorVencer> contexto) =>
        ProcesarAsync(contexto.Message, contexto.CancellationToken);

    /// <summary>Separado de Consume para poder probarlo sin MassTransit.</summary>
    public async Task ProcesarAsync(VacantePorVencer e, CancellationToken ct)
    {
        var ya = await db.Notificaciones
            .Where(x => x.EventoId == e.EventoId && x.UsuarioId == e.ReclutadorId)
            .Select(x => x.Canal)
            .ToListAsync(ct);

        var ahora = reloj.GetUtcNow();

        if (!ya.Contains(Canal.Web))
        {
            db.Notificaciones.Add(Fila(e, Canal.Web, ahora, EstadoEnvio.Enviada));
        }

        if (!ya.Contains(Canal.Email)
            && await db.Contactos.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == e.ReclutadorId, ct) is { } contacto
            && !string.IsNullOrWhiteSpace(contacto.Email))
        {
            var envio = await correo.EnviarAsync(contacto.Email, Asunto(e), Cuerpo(e), ct);
            var fila = Fila(e, Canal.Email, ahora, envio.Exito ? EstadoEnvio.Enviada : EstadoEnvio.Fallida);
            fila.EnviadaEn = envio.Exito ? ahora : null;
            fila.IdExterno = envio.IdExterno;
            fila.UltimoError = envio.CodigoError;
            db.Notificaciones.Add(fila);
        }

        await db.SaveChangesAsync(ct);
    }

    public static string Asunto(VacantePorVencer e) => $"NexTalent | Tu vacante «{e.Titulo}» vence pronto";

    public static string Cuerpo(VacantePorVencer e) =>
        $"NexTalent | Tu vacante «{e.Titulo}» vence el {e.ExpiraEn.ToOffset(HoraMexico):dd/MM/yyyy}.\n"
        + "Si sigues buscando candidatos, renuévala 30 días más desde «Publicar vacante».\n"
        + "Si no la renuevas, se cerrará sola y las postulaciones pendientes pasarán a «No seleccionado».";

    private static NotificacionFila Fila(VacantePorVencer e, Canal canal, DateTimeOffset ahora, EstadoEnvio estado) => new()
    {
        Id = Guid.CreateVersion7(),
        EventoId = e.EventoId,
        UsuarioId = e.ReclutadorId,
        EmpresaId = e.EmpresaId,
        VacanteId = e.VacanteId,
        TituloVacante = e.Titulo,
        // En el aviso web, CambiadoEn guarda la fecha de vencimiento para mostrarla en la bandeja.
        CambiadoEn = e.ExpiraEn,
        Canal = canal,
        Plantilla = Plantilla,
        EstadoEnvio = estado,
        Intentos = 1,
        CreadaEn = ahora,
        EnviadaEn = canal == Canal.Web ? ahora : null
    };
}
