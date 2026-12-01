namespace NexTalent.Identidad.Application.Auth;

public sealed record ResultadoLogin(string? AccessToken, DateTimeOffset? BloqueadoHasta = null)
{
    public bool EstaBloqueada => BloqueadoHasta is not null;
}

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
    public async Task<string?> LoginAsync(string email, string password, CancellationToken ct) =>
        (await AutenticarAsync(email, password, ct)).AccessToken;

    /// <summary>Autentica y distingue cuenta bloqueada temporalmente (RN-01, 5 fallos = 15 min).</summary>
    public async Task<ResultadoLogin> AutenticarAsync(string email, string password, CancellationToken ct)
    {
        var usuario = await usuarios.BuscarPorEmailAsync(email.Trim(), ct);

        // Siempre se verifica el hash: el tiempo de respuesta no revela si el correo existe ni si esta bloqueado.
        var coincide = verificador.Verificar(password, usuario?.PasswordHash ?? HashFicticio);
        if (usuario is null)
        {
            return new ResultadoLogin(null);
        }

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var intentos = usuario.IntentosFallidos;

        if (usuario.BloqueadoHasta is { } hasta)
        {
            if (hasta > ahora)
            {
                return new ResultadoLogin(null, new DateTimeOffset(DateTime.SpecifyKind(hasta, DateTimeKind.Utc)));
            }

            // Bloqueo vencido: el contador empieza de cero.
            await bloqueo.ReiniciarAsync(usuario.Id, ct);
            intentos = 0;
        }

        if (!coincide)
        {
            var bloqueada = await bloqueo.RegistrarFalloAsync(usuario.Id, usuario.Email, ahora, ct);
            return bloqueada
                ? new ResultadoLogin(null, new DateTimeOffset(DateTime.SpecifyKind(ahora.Add(PoliticaBloqueo.Duracion), DateTimeKind.Utc)))
                : new ResultadoLogin(null);
        }

        if (RolesToken.Normalizar(usuario.Rol) is not { } rol)
        {
            return new ResultadoLogin(null);
        }

        if (intentos > 0)
        {
            await bloqueo.ReiniciarAsync(usuario.Id, ct);
        }

        Guid? empresaId = rol == RolesToken.Reclutador ? usuario.EmpresaId : null;
        bool? reclutadorAprobado = rol == RolesToken.Reclutador ? usuario.ReclutadorAprobado : null;
        return new ResultadoLogin(emisor.Emitir(new DatosToken(usuario.Id, usuario.Email, rol, empresaId, reclutadorAprobado)));
    }
}