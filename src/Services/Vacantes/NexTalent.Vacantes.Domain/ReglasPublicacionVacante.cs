namespace NexTalent.Vacantes.Domain;

public enum ResultadoPermisoPublicacion
{
    Permitido,
    SinPermisoRolOEmpresa,
    ReclutadorNoAprobado
}

/// <summary>
/// Regla de autorización para publicar vacantes: exige rol Reclutador,
/// empresa_id válido y claim reclutador_aprobado = true.
/// </summary>
public static class ReglasPublicacionVacante
{
    public static ResultadoPermisoPublicacion ValidarClaims(
        string? rol,
        string? empresaIdClaim,
        string? reclutadorAprobadoClaim,
        out Guid empresaId)
    {
        empresaId = Guid.Empty;

        if (!string.Equals(rol, "Reclutador", StringComparison.OrdinalIgnoreCase)
            || !Guid.TryParse(empresaIdClaim, out empresaId)
            || empresaId == Guid.Empty)
        {
            empresaId = Guid.Empty;
            return ResultadoPermisoPublicacion.SinPermisoRolOEmpresa;
        }

        if (!bool.TryParse(reclutadorAprobadoClaim, out var aprobado) || !aprobado)
        {
            return ResultadoPermisoPublicacion.ReclutadorNoAprobado;
        }

        return ResultadoPermisoPublicacion.Permitido;
    }
}