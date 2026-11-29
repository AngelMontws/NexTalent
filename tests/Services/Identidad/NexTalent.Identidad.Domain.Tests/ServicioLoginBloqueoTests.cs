using NexTalent.Identidad.Application.Auth;
using Xunit;

namespace NexTalent.Identidad.Domain.Tests;

public sealed class ServicioLoginBloqueoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private sealed class Usuarios(UsuarioAutenticable? u) : IUsuariosAutenticacion
    {
        public Task<UsuarioAutenticable?> BuscarPorEmailAsync(string email, CancellationToken ct) => Task.FromResult(u);
    }

    private sealed class Verificador(bool ok) : IVerificadorContrasena
    {
        public bool Verificar(string contrasena, string? hash) => ok;
    }

    private sealed class Emisor : IEmisorToken
    {
        public string Emitir(DatosToken datos) => "token";
    }

    private sealed class Bloqueo : IBloqueoCuentas
    {
        public int Reinicios;
        public int Fallos;

        public Task ReiniciarAsync(Guid usuarioId, CancellationToken ct)
        {
            Reinicios++;
            return Task.CompletedTask;
        }

        public Task<bool> RegistrarFalloAsync(Guid usuarioId, string email, DateTime ahoraUtc, CancellationToken ct)
        {
            Fallos++;
            return Task.FromResult(false);
        }
    }

    private sealed class Reloj : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Ahora;
    }

    private static UsuarioAutenticable Usuario(int intentos = 0, DateTime? bloqueadoHasta = null) =>
        new(Guid.NewGuid(), "a@b.mx", "hash", "Candidato", null, intentos, bloqueadoHasta);

    private static ServicioLogin Crear(UsuarioAutenticable? u, bool passwordOk, Bloqueo b) =>
        new(new Usuarios(u), new Verificador(passwordOk), new Emisor(), b, new Reloj());

    [Fact]
    public async Task ContrasenaIncorrecta_RegistraFalloYDevuelveNull()
    {
        var b = new Bloqueo();
        var token = await Crear(Usuario(), false, b).LoginAsync("a@b.mx", "x", TestContext.Current.CancellationToken);

        Assert.Null(token);
        Assert.Equal(1, b.Fallos);
    }

    [Fact]
    public async Task CuentaBloqueada_RechazaAunConContrasenaCorrectaSinContarFallo()
    {
        var b = new Bloqueo();
        var u = Usuario(5, Ahora.UtcDateTime.AddMinutes(10));
        var token = await Crear(u, true, b).LoginAsync("a@b.mx", "ok", TestContext.Current.CancellationToken);

        Assert.Null(token);
        Assert.Equal(0, b.Fallos);
        Assert.Equal(0, b.Reinicios);
    }

    [Fact]
    public async Task BloqueoVencido_ReiniciaYPermiteEntrar()
    {
        var b = new Bloqueo();
        var u = Usuario(5, Ahora.UtcDateTime.AddMinutes(-1));
        var token = await Crear(u, true, b).LoginAsync("a@b.mx", "ok", TestContext.Current.CancellationToken);

        Assert.Equal("token", token);
        Assert.Equal(1, b.Reinicios);
    }

    [Fact]
    public async Task LoginExitosoConFallosPrevios_ReiniciaContador()
    {
        var b = new Bloqueo();
        var token = await Crear(Usuario(3), true, b).LoginAsync("a@b.mx", "ok", TestContext.Current.CancellationToken);

        Assert.Equal("token", token);
        Assert.Equal(1, b.Reinicios);
    }

    [Fact]
    public async Task LoginExitosoSinFallosPrevios_NoEscribeEnBase()
    {
        var b = new Bloqueo();
        await Crear(Usuario(0), true, b).LoginAsync("a@b.mx", "ok", TestContext.Current.CancellationToken);

        Assert.Equal(0, b.Reinicios);
    }

    [Fact]
    public async Task CorreoInexistente_DevuelveNullSinTocarContadores()
    {
        var b = new Bloqueo();
        var token = await Crear(null, false, b).LoginAsync("x@y.mx", "x", TestContext.Current.CancellationToken);

        Assert.Null(token);
        Assert.Equal(0, b.Fallos);
    }
}