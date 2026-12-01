using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NexTalent.Identidad.Application;
using NexTalent.Identidad.Application.Auth;
using NexTalent.Identidad.Infrastructure.Auth;
using NexTalent.Identidad.Infrastructure.Mensajeria;
using NexTalent.Identidad.Infrastructure.Persistence;

namespace NexTalent.Identidad.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentidadInfrastructure(
        this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<IdentidadDbContext>(o => UsarSqlServer(o, connectionString));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IServicioPerfil, ServicioPerfil>();
        services.AddScoped<AlmacenFotoPerfil>();

        // Login (#63). Se habia perdido al resolver el conflicto de #68.
        services.AddScoped<IUsuariosAutenticacion, UsuariosAutenticacionRepositorio>();
        services.AddSingleton<IVerificadorContrasena, VerificadorContrasenaPbkdf2>();
        services.AddSingleton<IEmisorToken>(sp => new EmisorTokenJwt(
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IBloqueoCuentas, BloqueoCuentasRepositorio>();
        services.AddScoped<ServicioLogin>();
        return services;
    }

    public static IServiceCollection AgregarMensajeria(
        this IServiceCollection services, string host, string usuario, string contrasena)
    {
        services.AddMassTransit(x =>
        {
            x.AddEntityFrameworkOutbox<IdentidadDbContext>(o =>
            {
                o.QueryDelay = TimeSpan.FromSeconds(1);
                o.UseSqlServer();
                o.UseBusOutbox();
            });

            x.AddConfigureEndpointsCallback((contexto, _, endpoint) =>
            {
                endpoint.UseMessageRetry(r => r.Intervals(100, 500, 1000, 5000));
                endpoint.UseEntityFrameworkOutbox<IdentidadDbContext>(contexto);
            });

            x.AddConsumer<ConsentimientoWhatsappCambiadoConsumidor>();

            x.UsingRabbitMq((contexto, rabbit) =>
            {
                rabbit.Host(host, "/", h =>
                {
                    h.Username(usuario);
                    h.Password(contrasena);
                });
                rabbit.ConfigureEndpoints(contexto);
            });
        });
        return services;
    }

    internal static void UsarSqlServer(DbContextOptionsBuilder options, string connectionString) =>
        options.UseSqlServer(
            connectionString,
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", IdentidadDbContext.Esquema));
}