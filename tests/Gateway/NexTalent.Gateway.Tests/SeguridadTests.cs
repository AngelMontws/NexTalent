using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace NexTalent.Gateway.Tests;

public sealed class SeguridadTests
{
    private static IAuthorizationService CrearAutorizador()
    {
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "NexTalent.Identidad",
                ["Jwt:Audience"] = "NexTalent.Api",
                ["Jwt:Key"] = "ClaveDePruebaConMasDeTreintaYDosCaracteres!"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarSeguridadGateway(cfg);
        return servicios.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal UsuarioConRol(string rol) =>
        new(new ClaimsIdentity(
            [new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", rol)],
            "Bearer"));

    private static ClaimsPrincipal UsuarioAnonimo() => new(new ClaimsIdentity());

    [Theory]
    [InlineData(Seguridad.PoliticaCandidato, "Candidato", true)]
    [InlineData(Seguridad.PoliticaCandidato, "Reclutador", false)]
    [InlineData(Seguridad.PoliticaCandidato, "Administrador", false)]
    [InlineData(Seguridad.PoliticaReclutador, "Reclutador", true)]
    [InlineData(Seguridad.PoliticaReclutador, "Candidato", false)]
    [InlineData(Seguridad.PoliticaReclutador, "Administrador", false)]
    [InlineData(Seguridad.PoliticaAdministrador, "Administrador", true)]
    [InlineData(Seguridad.PoliticaAdministrador, "Candidato", false)]
    [InlineData(Seguridad.PoliticaAdministrador, "Reclutador", false)]
    [InlineData(Seguridad.PoliticaCandidatoOReclutador, "Candidato", true)]
    [InlineData(Seguridad.PoliticaCandidatoOReclutador, "Reclutador", true)]
    [InlineData(Seguridad.PoliticaCandidatoOReclutador, "Administrador", false)]
    [InlineData(Seguridad.PoliticaAutenticado, "Candidato", true)]
    [InlineData(Seguridad.PoliticaAutenticado, "Reclutador", true)]
    [InlineData(Seguridad.PoliticaAutenticado, "Administrador", true)]
    public async Task Politica_evalua_rol_correctamente(string politica, string rol, bool esperado)
    {
        var autorizador = CrearAutorizador();
        var resultado = await autorizador.AuthorizeAsync(UsuarioConRol(rol), null, politica);
        Assert.Equal(esperado, resultado.Succeeded);
    }

    [Theory]
    [InlineData(Seguridad.PoliticaCandidato)]
    [InlineData(Seguridad.PoliticaReclutador)]
    [InlineData(Seguridad.PoliticaAdministrador)]
    [InlineData(Seguridad.PoliticaCandidatoOReclutador)]
    [InlineData(Seguridad.PoliticaAutenticado)]
    public async Task Politica_rechaza_usuario_sin_autenticar(string politica)
    {
        var autorizador = CrearAutorizador();
        var resultado = await autorizador.AuthorizeAsync(UsuarioAnonimo(), null, politica);
        Assert.False(resultado.Succeeded);
    }
}