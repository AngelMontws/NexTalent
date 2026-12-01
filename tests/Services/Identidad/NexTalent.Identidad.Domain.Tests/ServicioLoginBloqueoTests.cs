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
        public DatosToken? Ultimo { get; private set; }

        public string Emitir(DatosToken datos)
        {
            Ultimo = datos;
            return "token";
        }
    }

    private sealed class Bloqueo(bool activaBloqueo = false) : IBloqueoCuentas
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
            return Task.FromResult(activaBloqueo);
        }
    }

    private sealed class Reloj : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Ahora;
    }

    private static UsuarioAutenticable Usuario(
        int intentos = 0,
        DateTime? bloqueadoHasta = null,
        string rol = "Candidato",
        Guid? empresaId = null,
        bool reclutadorAprobado = false) =>
        new(Guid.NewGuid(), "a@b.mx", "hash", rol, empresaId, intentos, bloqueadoHasta, reclutadorAprobado);

    private static ServicioLogin Crear(UsuarioAutenticable? u, bool passwordOk, Bloqueo b, Emisor? emisor = null) =>
        new(new Usuarios(u), new Verificador(passwordOk), emisor ?? new Emisor(), b, new Reloj());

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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reclutador_PasaSuEstadoDeAprobacionAlToken(bool aprobado)
    {
        var emisor = new Emisor();
        var empresaId = Guid.NewGuid();
        var u = Usuario(rol: "Reclutador", empresaId: empresaId, reclutadorAprobado: aprobado);

        var token = await Crear(u, true, new Bloqueo(), emisor)
            .LoginAsync("a@b.mx", "ok", TestContext.Current.CancellationToken);

        Assert.Equal("token", token);
        Assert.Equal(empresaId, emisor.Ultimo!.EmpresaId);
        Assert.Equal(aprobado, emisor.Ultimo.ReclutadorAprobado);
    }

    [Fact]
    public async Task Candidato_NoIncluyeClaimDeReclutadorAprobado()
    {
        var emisor = new Emisor();
        var u = Usuario(rol: "Candidato", reclutadorAprobado: true);

        await Crear(u, true, new Bloqueo(), emisor)
            .LoginAsync("a@b.mx", "ok", TestContext.Current.CancellationToken);

        Assert.Null(emisor.Ultimo!.EmpresaId);
        Assert.Null(emisor.Ultimo.ReclutadorAprobado);
    }

    [Fact]
    public async Task Autenticar_QuintoFallo_IndicaCuentaBloqueadaPor15Minutos()
    {
        var b = new Bloqueo(activaBloqueo: true);
        var r = await Crear(Usuario(4), false, b).AutenticarAsync("a@b.mx", "mal", TestContext.Current.CancellationToken);

        Assert.Null(r.AccessToken);
        Assert.True(r.EstaBloqueada);
        Assert.Equal(Ahora.AddMinutes(15), r.BloqueadoHasta);
        Assert.Equal(1, b.Fallos);
    }

    [Fact]
    public async Task Autenticar_MientrasSigueBloqueada_IndicaBloqueoHastaVencimiento()
    {
        var b = new Bloqueo();
        var hasta = Ahora.UtcDateTime.AddMinutes(12);
        var r = await Crear(Usuario(5, hasta), true, b).AutenticarAsync("a@b.mx", "ok", TestContext.Current.CancellationToken);

        Assert.Null(r.AccessToken);
        Assert.True(r.EstaBloqueada);
        Assert.Equal(new DateTimeOffset(hasta, TimeSpan.Zero), r.BloqueadoHasta);
    }
}