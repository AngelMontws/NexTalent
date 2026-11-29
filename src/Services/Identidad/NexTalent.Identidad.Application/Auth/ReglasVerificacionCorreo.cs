using System.Security.Cryptography;
using System.Text;

namespace NexTalent.Identidad.Application.Auth;

public enum EstadoTokenVerificacion
{
    Valido,
    YaUsado,
    Expirado
}

/// <summary>HU-01.01 criterio 3: enlace de verificación de correo válido por 24 horas y de un solo uso.</summary>
public static class ReglasVerificacionCorreo
{
    public static readonly TimeSpan Vigencia = TimeSpan.FromHours(24);

    public static string GenerarTokenPlano()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string HashearToken(string tokenPlano)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(tokenPlano.Trim()));
        return Convert.ToHexStringLower(hash);
    }

    public static EstadoTokenVerificacion Evaluar(DateTime? usadoEnUtc, DateTime expiraEnUtc, DateTime ahoraUtc)
    {
        if (usadoEnUtc is not null)
        {
            return EstadoTokenVerificacion.YaUsado;
        }

        return expiraEnUtc <= ahoraUtc
            ? EstadoTokenVerificacion.Expirado
            : EstadoTokenVerificacion.Valido;
    }
}