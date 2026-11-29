namespace NexTalent.Identidad.Application.Auth;

/// <summary>RN-01: 5 intentos fallidos consecutivos bloquean la cuenta 15 minutos.</summary>
public static class PoliticaBloqueo
{
    public const int MaximoIntentos = 5;
    public static readonly TimeSpan Duracion = TimeSpan.FromMinutes(15);
}