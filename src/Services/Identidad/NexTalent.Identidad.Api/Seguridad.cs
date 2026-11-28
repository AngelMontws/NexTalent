using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace NexTalent.Identidad.Api;

public static class Seguridad
{
    public const string PoliticaCandidato = "Candidato";
    public const string PoliticaCandidatoOReclutador = "CandidatoOReclutador";
    public const string RolCandidato = "Candidato";
    public const string RolReclutador = "Reclutador";
    public const int BytesMinimosClave = 32;

    public static IServiceCollection AgregarJwtIdentidad(this IServiceCollection servicios, IConfiguration cfg)
    {
        var clave = cfg["Jwt:Key"];
        servicios.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = cfg["Jwt:Issuer"] ?? "NexTalent.Identidad",
                ValidAudience = cfg["Jwt:Audience"] ?? "NexTalent.Api",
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
        });

        servicios.AddAuthorizationBuilder()
            .AddPolicy(PoliticaCandidato, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => TieneRol(c.User, RolCandidato)))
            .AddPolicy(PoliticaCandidatoOReclutador, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => TieneRol(c.User, RolCandidato) || TieneRol(c.User, RolReclutador)));

        return servicios;
    }

    public static bool TieneRol(ClaimsPrincipal usuario, string rol) =>
        usuario.FindAll("role").Any(c => string.Equals(c.Value, rol, StringComparison.OrdinalIgnoreCase));
}