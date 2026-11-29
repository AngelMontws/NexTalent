namespace NexTalent.Postulaciones.Domain;

public sealed record ResultadoIndiceRespuesta(int Total, int Respondidas, decimal Porcentaje);

/// <summary>
/// HU-05.03 c3. Misma regla que la vista postulaciones.vw_IndiceRespuestaEmpresa (02_Objetos_Extra.sql):
/// una postulación cuenta como respondida si ya salió de «Enviada», salvo que su último cambio haya sido
/// el cierre automático del sistema (causa VacanteCerrada o sin usuario). Así una empresa no sube su índice
/// dejando caducar vacantes sin contestar.
/// </summary>
public static class IndiceRespuesta
{
    public static bool EsRespondida(Postulacion p)
    {
        if (p.EstadoActual == EstadoPostulacion.Enviada)
        {
            return false;
        }

        var ultimo = p.Historial.MaxBy(c => c.Secuencia);
        var cierreAutomatico = p.EstadoActual == EstadoPostulacion.NoSeleccionado
            && ultimo is not null
            && (ultimo.Causa == CausaCambio.VacanteCerrada || ultimo.CambiadoPor is null);
        return !cierreAutomatico;
    }

    public static ResultadoIndiceRespuesta Calcular(IEnumerable<Postulacion> postulaciones)
    {
        var lista = postulaciones.ToList();
        var respondidas = lista.Count(EsRespondida);
        var porcentaje = lista.Count == 0
            ? 0m
            : Math.Round(respondidas * 100m / lista.Count, 2, MidpointRounding.AwayFromZero);
        return new ResultadoIndiceRespuesta(lista.Count, respondidas, porcentaje);
    }
}
