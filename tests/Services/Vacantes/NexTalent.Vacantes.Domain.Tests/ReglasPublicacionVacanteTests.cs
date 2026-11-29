namespace NexTalent.Vacantes.Domain.Tests;

public class ReglasPublicacionVacanteTests
{
    private static readonly string EmpresaValida = Guid.NewGuid().ToString();

    [Theory]
    [InlineData("true")]
    [InlineData("True")]
    public void ReclutadorConEmpresaYAprobado_EsPermitido(string claimAprobado)
    {
        var resultado = ReglasPublicacionVacante.ValidarClaims(
            "Reclutador", EmpresaValida, claimAprobado, out var empresaId);

        Assert.Equal(ResultadoPermisoPublicacion.Permitido, resultado);
        Assert.Equal(Guid.Parse(EmpresaValida), empresaId);
    }

    [Theory]
    [InlineData("false")]
    [InlineData("False")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalido")]
    public void ReclutadorNoAprobadoOSinClaim_EsRechazado(string? claimAprobado)
    {
        var resultado = ReglasPublicacionVacante.ValidarClaims(
            "Reclutador", EmpresaValida, claimAprobado, out _);

        Assert.Equal(ResultadoPermisoPublicacion.ReclutadorNoAprobado, resultado);
    }

    [Theory]
    [InlineData("Candidato", "11111111-1111-1111-1111-111111111101")]
    [InlineData("Administrador", "11111111-1111-1111-1111-111111111101")]
    [InlineData(null, "11111111-1111-1111-1111-111111111101")]
    [InlineData("Reclutador", null)]
    [InlineData("Reclutador", "00000000-0000-0000-0000-000000000000")]
    [InlineData("Reclutador", "no-es-guid")]
    public void RolOEmpresaInvalidos_RechazaPorRolOEmpresa(string? rol, string? empresaClaim)
    {
        var resultado = ReglasPublicacionVacante.ValidarClaims(
            rol, empresaClaim, "true", out var empresaId);

        Assert.Equal(ResultadoPermisoPublicacion.SinPermisoRolOEmpresa, resultado);
        Assert.Equal(Guid.Empty, empresaId);
    }
}