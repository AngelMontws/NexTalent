namespace NexTalent.Identidad.Application.Auth;

public sealed class ServicioLogin(
    IUsuariosAutenticacion usuarios,
    IVerificadorContrasena verificador,
    IEmisorToken emisor,
    IBloqueoCuentas bloqueo,
    TimeProvider reloj)
{
    // Hash valido pero inexistente: iguala el tiempo de respuesta cuando el correo no existe.
    private static readonly string HashFicticio =
        $"PBKDF2$100000${Convert.ToBase64String(new byte[16])}${Convert.ToBase64String(new byte[32])}";

    /// <returns>El JWT, o null si las credenciales no son validas o la cuenta esta bloqueada.</returns>
    public async Task<string?> LoginAsync(string email, string password, CancellationToken ct)
    {
        var usuario = await usuarios.BuscarPorEmailAsync(email.Trim(), ct);

        // Siempre se verifica el hash: el tiempo de respuesta no revela si el correo existe ni si esta bloqueado.
        var coincide = verificador.Verificar(password, usuario?.PasswordHash ?? HashFicticio);
        if (usuario is null)
        {
            return null;
        }

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var intentos = usuario.IntentosFallidos;

        if (usuario.BloqueadoHasta is { } hasta)
        {
            if (hasta > ahora)
            {
                // Bloqueada: mismo mensaje generico, aunque la contrasena sea correcta.
                return null;
            }

            // Bloqueo vencido: el contador empieza de cero.
            await bloqueo.ReiniciarAsync(usuario.Id, ct);
            intentos = 0;
        }

        if (!coincide)
        {
            await bloqueo.RegistrarFalloAsync(usuario.Id, usuario.Email, ahora, ct);
            return null;
        }

        if (RolesToken.Normalizar(usuario.Rol) is not { } rol)
        {
            return null;
        }

        if (intentos > 0)
        {
            await bloqueo.ReiniciarAsync(usuario.Id, ct);
        }

        Guid? empresaId = rol == RolesToken.Reclutador ? usuario.EmpresaId : null;
        bool? reclutadorAprobado = rol == RolesToken.Reclutador ? usuario.ReclutadorAprobado : null;
        return emisor.Emitir(new DatosToken(usuario.Id, usuario.Email, rol, empresaId, reclutadorAprobado));
    }
}