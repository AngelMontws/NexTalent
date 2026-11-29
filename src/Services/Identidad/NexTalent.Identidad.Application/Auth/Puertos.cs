namespace NexTalent.Identidad.Application.Auth;

public static class RolesToken
{
    public const string Candidato = "Candidato";
    public const string Reclutador = "Reclutador";
    public const string Administrador = "Administrador";

    public static string? Normalizar(string? rol) => rol?.Trim().ToLowerInvariant() switch
    {
        "candidato" => Candidato,
        "reclutador" => Reclutador,
        "administrador" or "admin" => Administrador,
        _ => null
    };
}

public sealed record UsuarioAutenticable(
    Guid Id,
    string Email,
    string PasswordHash,
    string Rol,
    Guid? EmpresaId,
    int IntentosFallidos = 0,
    DateTime? BloqueadoHasta = null,
    bool ReclutadorAprobado = false);

public sealed record DatosToken(
    Guid UsuarioId,
    string Email,
    string Rol,
    Guid? EmpresaId,
    bool? ReclutadorAprobado = null);

public interface IUsuariosAutenticacion
{
    Task<UsuarioAutenticable?> BuscarPorEmailAsync(string email, CancellationToken ct);
}

public interface IVerificadorContrasena
{
    bool Verificar(string contrasena, string? hashAlmacenado);
}

public interface IEmisorToken
{
    /// <exception cref="JwtNoConfiguradoException">Jwt:Key ausente o menor a 32 caracteres.</exception>
    string Emitir(DatosToken datos);
}

/// <summary>Contador de intentos fallidos y bloqueo temporal (HU-01.03, RN-01).</summary>
public interface IBloqueoCuentas
{
    /// <summary>Intentos en 0 y bloqueado_hasta en NULL.</summary>
    Task ReiniciarAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>
    /// Suma un intento fallido (atomico). Al llegar a <see cref="PoliticaBloqueo.MaximoIntentos"/> fija
    /// bloqueado_hasta = ahoraUtc + 15 min y solicita el aviso por correo.
    /// </summary>
    /// <returns>true si este fallo activo el bloqueo.</returns>
    Task<bool> RegistrarFalloAsync(Guid usuarioId, string email, DateTime ahoraUtc, CancellationToken ct);
}

public sealed class JwtNoConfiguradoException()
    : Exception("Jwt:Key no esta configurada o tiene menos de 32 caracteres.");