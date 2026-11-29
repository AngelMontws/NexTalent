using MassTransit;
using Microsoft.EntityFrameworkCore;
using NexTalent.Contracts;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Domain;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Infrastructure.Mensajeria;

/// <summary>
/// HU-08.03: el administrador decidió sobre una vacante reportada. El reclutador recibe un aviso en la bandeja
/// (plantilla «VacanteModerada:&lt;Accion&gt;») y un correo con el motivo. Idempotente por EventoId + canal.
/// </summary>
public sealed class VacanteModeradaConsumidor(NotificacionesDbContext db, ICorreo correo, TimeProvider reloj)
    : IConsumer<VacanteModerada>
{
    public const string PrefijoPlantilla = "VacanteModerada:";

    public Task Consume(ConsumeContext<VacanteModerada> contexto) =>
        ProcesarAsync(contexto.Message, contexto.CancellationToken);

    /// <summary>Separado de Consume para poder probarlo sin MassTransit.</summary>
    public async Task ProcesarAsync(VacanteModerada e, CancellationToken ct)
    {
        var ya = await db.Notificaciones
            .Where(x => x.EventoId == e.EventoId && x.UsuarioId == e.ReclutadorId)
            .Select(x => x.Canal)
            .ToListAsync(ct);
        var ahora = reloj.GetUtcNow();
        var plantilla = PrefijoPlantilla + e.Accion;

        if (!ya.Contains(Canal.Web))
        {
            db.Notificaciones.Add(Fila(e, plantilla, Canal.Web, ahora, EstadoEnvio.Enviada));
        }

        if (!ya.Contains(Canal.Email)
            && await db.Contactos.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == e.ReclutadorId, ct) is { Email.Length: > 0 } contacto)
        {
            var envio = await correo.EnviarAsync(contacto.Email, Asunto(e), Cuerpo(e), ct);
            var fila = Fila(e, plantilla, Canal.Email, ahora, envio.Exito ? EstadoEnvio.Enviada : EstadoEnvio.Fallida);
            fila.EnviadaEn = envio.Exito ? ahora : null;
            fila.IdExterno = envio.IdExterno;
            fila.UltimoError = envio.CodigoError;
            db.Notificaciones.Add(fila);
        }

        await db.SaveChangesAsync(ct);
    }

    private static bool Cerrada(VacanteModerada e) => !string.Equals(e.Accion, "Aprobada", StringComparison.OrdinalIgnoreCase);

    public static string Asunto(VacanteModerada e) => Cerrada(e)
        ? $"NexTalent | Cerramos tu vacante «{e.Titulo}»"
        : $"NexTalent | Tu vacante «{e.Titulo}» vuelve a estar publicada";

    public static string Cuerpo(VacanteModerada e) => Cerrada(e)
        ? $"NexTalent | Tu vacante «{e.Titulo}» recibió reportes y un administrador la cerró.\n"
          + $"Motivo: {e.Motivo}\n"
          + "Las postulaciones pendientes pasaron a «No seleccionado». Si crees que es un error, responde a este correo."
        : $"NexTalent | Revisamos los reportes de tu vacante «{e.Titulo}» y vuelve a estar publicada.\n"
          + $"Observaciones: {e.Motivo}";

    private static NotificacionFila Fila(VacanteModerada e, string plantilla, Canal canal, DateTimeOffset ahora, EstadoEnvio estado) => new()
    {
        Id = Guid.CreateVersion7(),
        EventoId = e.EventoId,
        UsuarioId = e.ReclutadorId,
        EmpresaId = e.EmpresaId,
        VacanteId = e.VacanteId,
        TituloVacante = e.Titulo,
        Canal = canal,
        Plantilla = plantilla,
        EstadoEnvio = estado,
        Intentos = 1,
        CreadaEn = ahora,
        EnviadaEn = canal == Canal.Web ? ahora : null
    };
}
