using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NexTalent.Notificaciones.Application;
using NexTalent.Notificaciones.Infrastructure.Data;

namespace NexTalent.Notificaciones.Infrastructure;

/// <summary>Datos del servidor SMTP (sección "Smtp"; en Docker: SMTP_* del .env).</summary>
public sealed record OpcionesSmtp(string Host, int Puerto, string Usuario, string Contrasena, string Remitente, string NombreRemitente)
{
    /// <summary>
    /// Dominios de las cuentas sembradas y de prueba: no existen, así que se mandan al simulador en lugar de a Gmail
    /// (cada rebote cuenta en contra de la cuenta remitente). Se cambia con Smtp:DominiosSimulados (separados por coma).
    /// </summary>
    public IReadOnlySet<string> DominiosSimulados { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "nextalent.mx", "empresa1.mx", "empresa2.mx", "ejemplo.com", "example.com", "tecbajio.mx", "logpeninsular.mx" };

    public bool EsSimulado(string email) =>
        email.LastIndexOf('@') is var i and >= 0 && DominiosSimulados.Contains(email[(i + 1)..].Trim());

    /// <summary>Devuelve null si falta host, usuario o contraseña: entonces se usa el simulador.</summary>
    public static OpcionesSmtp? Leer(IConfiguration configuracion)
    {
        var host = configuracion["Smtp:Host"];
        var usuario = configuracion["Smtp:User"];
        var contrasena = configuracion["Smtp:Password"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(contrasena))
        {
            return null;
        }

        var puerto = int.TryParse(configuracion["Smtp:Port"], out var p) && p > 0 ? p : 587;
        var remitente = configuracion["Smtp:From"] is { Length: > 0 } f ? f : usuario;
        // Las contraseñas de aplicación de Gmail se muestran con espacios ("abcd efgh ..."): se quitan.
        var opciones = new OpcionesSmtp(host.Trim(), puerto, usuario.Trim(), contrasena.Replace(" ", ""), remitente.Trim(),
            configuracion["Smtp:FromName"] is { Length: > 0 } n ? n : "NexTalent");
        return configuracion["Smtp:DominiosSimulados"] is { } lista
            ? opciones with
            {
                DominiosSimulados = lista.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase)
            }
            : opciones;
    }
}

/// <summary>
/// Correo real por SMTP con STARTTLS (por ejemplo Gmail con contraseña de aplicación, puerto 587).
/// También deja una copia en la bandeja del simulador, que solo se puede leer en Development.
/// Nunca registra el cuerpo del correo en los logs (puede llevar enlaces de verificación).
/// </summary>
public sealed class CorreoSmtp(OpcionesSmtp opciones, SimuladorCorreo copia, ILogger<CorreoSmtp> log) : ICorreo
{
    public async Task<ResultadoEnvio> EnviarAsync(string email, string asunto, string texto, CancellationToken ct)
    {
        if (opciones.EsSimulado(email))
        {
            return await copia.EnviarAsync(email, asunto, texto, ct);
        }

        using var mensaje = new MailMessage
        {
            From = new MailAddress(opciones.Remitente, opciones.NombreRemitente, Encoding.UTF8),
            Subject = asunto,
            SubjectEncoding = Encoding.UTF8,
            Body = texto,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };

        try
        {
            mensaje.To.Add(new MailAddress(email));
        }
        catch (FormatException)
        {
            return ResultadoEnvio.Fallo("correo_invalido", permanente: true);
        }

        using var cliente = new SmtpClient(opciones.Host, opciones.Puerto)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(opciones.Usuario, opciones.Contrasena),
            Timeout = 20_000
        };

        try
        {
            await cliente.SendMailAsync(mensaje, ct);
        }
        catch (SmtpFailedRecipientException ex)
        {
            log.LogWarning("Correo rechazado por el servidor ({Estado}) con asunto '{Asunto}'.", ex.StatusCode, asunto);
            return ResultadoEnvio.Fallo($"smtp_{ex.StatusCode}", permanente: true);
        }
        catch (SmtpException ex)
        {
            log.LogWarning("No se pudo enviar el correo ({Estado}) con asunto '{Asunto}': {Error}", ex.StatusCode, asunto, ex.Message);
            return ResultadoEnvio.Fallo($"smtp_{ex.StatusCode}");
        }

        var id = $"smtp.{Guid.NewGuid():N}";
        copia.Guardar(id, email, asunto, texto);
        log.LogInformation("Correo enviado por SMTP con id {IdExterno} y asunto '{Asunto}'.", id, asunto);
        return ResultadoEnvio.Ok(id);
    }
}
