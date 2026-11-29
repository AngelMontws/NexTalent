using System.Text;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NexTalent.Vacantes.Api.Middleware;
using NexTalent.Vacantes.Infrastructure;
using NexTalent.Vacantes.Infrastructure.Persistence;
using NexTalent.Vacantes.Infrastructure.Tareas;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(opciones =>
{
    opciones.IncludeScopes = true;
    opciones.SingleLine = true;
    opciones.TimestampFormat = "HH:mm:ss ";
});

builder.Services.AddControllers();
builder.Services.AddHealthChecks();
builder.Services.AddSwaggerGen(opciones =>
{
    opciones.SwaggerDoc("v1", new() { Title = "NexTalent - Vacantes", Version = "v1" });
});

if (builder.Configuration["Jwt:Key"] is { Length: >= 32 } jwtKey)
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "NexTalent.Identidad",
                ValidateAudience = true,
                ValidAudience = builder.Configuration["Jwt:Audience"] ?? "NexTalent.Api",
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = "sub",
                RoleClaimType = "role"
            };
        });
}
else
{
    builder.Services.AddAuthentication();
}
builder.Services.AddAuthorization();

var conexion = builder.Configuration.GetConnectionString("DefaultConnection");
if (!string.IsNullOrWhiteSpace(conexion))
{
    builder.Services.AddVacantesInfrastructure(conexion);

    builder.Services.AddHangfire(cfg => cfg
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(conexion, new SqlServerStorageOptions
        {
            // Esquema propio: si comparte [HangFire] con Notificaciones, cada servidor intenta programar
            // las tareas del otro, no puede cargar su clase y las deshabilita (JobLoadException).
            SchemaName = "HangFireVacantes",
            PrepareSchemaIfNecessary = true
        }));
    builder.Services.AddHangfireServer(o =>
    {
        o.ServerName = "vacantes";
        o.Queues = ["vacantes"];
    });

    if (builder.Configuration["RabbitMq:Host"] is { Length: > 0 } rabbit)
    {
        builder.Services.AgregarMensajeria(
            rabbit,
            builder.Configuration["RabbitMq:Username"] ?? "",
            builder.Configuration["RabbitMq:Password"] ?? "");
    }
}

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(opciones =>
        opciones.SwaggerEndpoint("/swagger/v1/swagger.json", "NexTalent - Vacantes v1"));

    if (!string.IsNullOrWhiteSpace(conexion) && app.Configuration.GetValue<bool>("DatabaseSeed:RunInitializers"))
    {
        using var alcance = app.Services.CreateScope();
        var seed50k = app.Configuration.GetValue<bool>("DatabaseSeed:SeedBenchmark50k");
        await VacantesDbInitializer.EjecutarAsync(
            alcance.ServiceProvider.GetRequiredService<VacantesDbContext>(),
            seed50k,
            default);
    }
}

if (!string.IsNullOrWhiteSpace(conexion))
{
    using var alcanceHangfire = app.Services.CreateScope();
    var recurrentes = alcanceHangfire.ServiceProvider.GetRequiredService<IRecurringJobManager>();
    recurrentes.AddOrUpdate<TrabajoCaducidadVacantes>(
        "vacantes-caducidad-diaria",
        "vacantes",
        t => t.EjecutarAsync(CancellationToken.None),
        Cron.Daily(6, 0));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();