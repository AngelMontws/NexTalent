using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace NexTalent.Gateway;

/// <summary>
/// Validacion JWT y politicas RBAC en el API Gateway (HU-01.03 c4, RNF-04, RNF-05).
/// Usa los mismos parametros y nombres de claims (sub, role) que Identidad.
/// </summary>
public static class Seguridad
{
    public const int BytesMinimosClave = 32;

    public const string RolCandidato = "Candidato";
    public const string RolReclutador = "Reclutador";
    public const string RolAdministrador = "Administrador";

    public const string PoliticaCandidato = "Candidato";
    public const string PoliticaReclutador = "Reclutador";
    public const string PoliticaAdministrador = "Administrador";
    public const string PoliticaCandidatoOReclutador = "CandidatoOReclutador";
    public const string PoliticaAutenticado = "Autenticado";

    private const string RutaHubEstatus = "/hubs/estatus";

    public static IServiceCollection AgregarSeguridadGateway(
        this IServiceCollection servicios, IConfiguration configuracion)
    {
        var clave = configuracion["Jwt:Key"];
        servicios.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = configuracion["Jwt:Issuer"] ?? "NexTalent.Identidad",
                    ValidAudience = configuracion["Jwt:Audience"] ?? "NexTalent.Api",
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                    IssuerSigningKey = clave is { Length: >= BytesMinimosClave }
                        ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave))
                        : null
                };

                // SignalR envia el JWT por ?access_token= en WebSocket/SSE.
                o.Events = new JwtBearerEvents
                {
                    OnMessageReceived = contexto =>
                    {
                        if (contexto.HttpContext.Request.Path.StartsWithSegments(RutaHubEstatus)
                            && contexto.Request.Query["access_token"] is { Count: > 0 } token)
                        {
                            contexto.Token = token;
                        }

                        return Task.CompletedTask;
                    }
                };
            });

        servicios.AddAuthorizationBuilder()
            .AddPolicy(PoliticaAutenticado, p => p.RequireAuthenticatedUser())
            .AddPolicy(PoliticaCandidato, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => TieneRol(c.User, RolCandidato)))
            .AddPolicy(PoliticaReclutador, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => TieneRol(c.User, RolReclutador)))
            .AddPolicy(PoliticaAdministrador, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => TieneRol(c.User, RolAdministrador)))
            .AddPolicy(PoliticaCandidatoOReclutador, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => TieneRol(c.User, RolCandidato) || TieneRol(c.User, RolReclutador)));

        return servicios;
    }

    public static bool TieneRol(ClaimsPrincipal usuario, string rol) =>
        usuario.FindAll("role").Any(c => string.Equals(c.Value, rol, StringComparison.OrdinalIgnoreCase));
}