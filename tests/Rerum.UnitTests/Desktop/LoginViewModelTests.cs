using System.Net;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.UnitTests.Desktop;

public sealed class LoginViewModelTests
{
    [Fact]
    public void CargaUltimoUsuarioDesdePreferencias()
    {
        PreferenciasFalsas preferencias = new(new PreferenciasLocalesDto
        {
            UltimoUsuario = "admin.inicial"
        });

        LoginViewModel vm = new(new ClienteAuthFalso(), new AlmacenSesionEnMemoria(), preferencias);

        Assert.Equal("admin.inicial", vm.Usuario);
        Assert.Empty(vm.UrlServidor);
    }

    [Fact]
    public async Task LoginExitosoGuardaSesionEnMemoriaYLimpiaPassword()
    {
        ClienteAuthFalso cliente = new();
        AlmacenSesionEnMemoria almacen = new();
        PreferenciasFalsas preferencias = new();
        LoginViewModel vm = new(cliente, almacen, preferencias)
        {
            UrlServidor = "https://inventario.local:7250/",
            Usuario = "admin.inicial",
            Password = "ClaveSegura2026!"
        };

        bool completado = false;
        bool passwordsLimpiadas = false;
        vm.LoginCompletado += (_, _) => completado = true;
        vm.LimpiarPasswordsSolicitado += (_, _) => passwordsLimpiadas = true;

        await vm.IniciarSesionAsync();

        Assert.True(completado);
        Assert.True(passwordsLimpiadas);
        Assert.True(string.IsNullOrEmpty(vm.Password));
        Assert.True(almacen.EstaAutenticado);
        Assert.Equal("token-valido", almacen.Token);
        Assert.Equal("admin.inicial", preferencias.UltimoGuardado?.UltimoUsuario);
        Assert.False(vm.TieneError);
    }

    [Fact]
    public async Task NoEnviaCredencialesSiElServidorNoPasaVerificacion()
    {
        ClienteAuthFalso cliente = new() { ServidorValido = false };
        AlmacenSesionEnMemoria almacen = new();
        LoginViewModel vm = new(cliente, almacen, new PreferenciasFalsas())
        {
            UrlServidor = "https://inventario.local:7250/",
            Usuario = "admin.inicial",
            Password = "ClaveSegura2026!"
        };

        await vm.IniciarSesionAsync();

        Assert.Equal(0, cliente.LlamadasLogin);
        Assert.False(almacen.EstaAutenticado);
        Assert.True(vm.TieneError);
        Assert.True(vm.MostrarConfiguracionServidor);
        Assert.True(string.IsNullOrEmpty(vm.Password));
    }

    [Fact]
    public async Task LoginConPasswordTemporalActivaCambioObligatorio()
    {
        ClienteAuthFalso cliente = new() { DebeCambiarPassword = true };
        AlmacenSesionEnMemoria almacen = new();
        LoginViewModel vm = new(cliente, almacen, new PreferenciasFalsas())
        {
            UrlServidor = "https://inventario.local:7250/",
            Usuario = "admin.inicial",
            Password = "Temporal2026!"
        };

        bool completado = false;
        vm.LoginCompletado += (_, _) => completado = true;

        await vm.IniciarSesionAsync();

        Assert.False(completado);
        Assert.True(vm.ModoCambioPassword);
        Assert.True(almacen.EstaAutenticado);

        vm.PasswordNueva = "NuevaClaveSegura2026!";
        vm.ConfirmacionPassword = "NuevaClaveSegura2026!";

        await vm.CambiarPasswordAsync();

        Assert.True(completado);
        Assert.False(vm.ModoCambioPassword);
        Assert.False(almacen.UsuarioActual!.DebeCambiarPassword);
        Assert.Equal(1, cliente.LlamadasCambioPassword);
        Assert.True(string.IsNullOrEmpty(vm.PasswordNueva));
        Assert.True(string.IsNullOrEmpty(vm.ConfirmacionPassword));
    }

    [Fact]
    public async Task CambioPasswordValidaLongitudYConfirmacionAntesDeEnviar()
    {
        ClienteAuthFalso cliente = new() { DebeCambiarPassword = true };
        AlmacenSesionEnMemoria almacen = new();
        LoginViewModel vm = new(cliente, almacen, new PreferenciasFalsas())
        {
            UrlServidor = "https://inventario.local:7250/",
            Usuario = "admin.inicial",
            Password = "Temporal2026!"
        };

        await vm.IniciarSesionAsync();

        vm.PasswordNueva = "corta";
        vm.ConfirmacionPassword = "corta";
        await vm.CambiarPasswordAsync();

        Assert.True(vm.TieneError);
        Assert.Equal(0, cliente.LlamadasCambioPassword);

        vm.PasswordNueva = "NuevaClaveSegura2026!";
        vm.ConfirmacionPassword = "OtraClaveSegura2026!";
        await vm.CambiarPasswordAsync();

        Assert.True(vm.TieneError);
        Assert.Equal(0, cliente.LlamadasCambioPassword);
    }

    [Fact]
    public async Task CancelarCambioPasswordCierraSesionYLimpiarAlmacen()
    {
        ClienteAuthFalso cliente = new() { DebeCambiarPassword = true };
        AlmacenSesionEnMemoria almacen = new();
        LoginViewModel vm = new(cliente, almacen, new PreferenciasFalsas())
        {
            UrlServidor = "https://inventario.local:7250/",
            Usuario = "admin.inicial",
            Password = "Temporal2026!"
        };

        await vm.IniciarSesionAsync();
        await vm.CancelarCambioPasswordAsync();

        Assert.False(vm.ModoCambioPassword);
        Assert.False(almacen.EstaAutenticado);
        Assert.Equal(1, cliente.LlamadasLogout);
    }

    [Fact]
    public async Task SesionActivaMuestraErrorYLimpiaPassword()
    {
        ClienteAuthFalso cliente = new()
        {
            ErrorAlIniciar = new ApiClienteException(
                HttpStatusCode.Conflict,
                "sesion_activa",
                "Ya existe una sesión activa en otro equipo.")
        };
        AlmacenSesionEnMemoria almacen = new();
        LoginViewModel vm = new(cliente, almacen, new PreferenciasFalsas())
        {
            UrlServidor = "https://inventario.local:7250/",
            Usuario = "admin.inicial",
            Password = "ClaveSegura2026!"
        };

        await vm.IniciarSesionAsync();

        Assert.False(almacen.EstaAutenticado);
        Assert.Equal("Ya existe una sesión activa en otro equipo.", vm.MensajeError);
        Assert.True(string.IsNullOrEmpty(vm.Password));
    }

    [Theory]
    [InlineData("ftp://servidor:21", false)]
    [InlineData("", false)]
    [InlineData("http://192.168.10.20:5246", false)]
    [InlineData("https://inventario.local:7250/", true)]
    public void ConfiguracionValidaEsquemasPermitidos(string url, bool esperado)
    {
        bool ok = ConfiguracionServidor.IntentarDesdeHttps(url, out _);
        Assert.Equal(esperado, ok);
    }

    [Fact]
    public async Task ProbarConexionActualizaEstadoSegunRespuestaDelServidor()
    {
        ClienteAuthFalso cliente = new() { ServidorValido = true };
        LoginViewModel vm = new(cliente, new AlmacenSesionEnMemoria(), new PreferenciasFalsas())
        {
            UrlServidor = "https://inventario.local:7250/"
        };

        await vm.ProbarConexionAsync();
        Assert.True(vm.ServidorVerificado);
        Assert.True(vm.TieneEstadoServidor);

        cliente.ServidorValido = false;
        await vm.ProbarConexionAsync();
        Assert.False(vm.ServidorVerificado);
    }

    [Fact]
    public async Task LoginConCamposVaciosNoLlamaAlServidor()
    {
        ClienteAuthFalso cliente = new();
        LoginViewModel vm = new(cliente, new AlmacenSesionEnMemoria(), new PreferenciasFalsas())
        {
            UrlServidor = "https://inventario.local:7250/",
            Usuario = "   ",
            Password = string.Empty
        };

        await vm.IniciarSesionAsync();

        Assert.True(vm.TieneError);
        Assert.Equal(0, cliente.LlamadasLogin);
    }

    private sealed class PreferenciasFalsas(PreferenciasLocalesDto? inicial = null)
        : IPreferenciasUsuarioLocal
    {
        private PreferenciasLocalesDto _datos = inicial ?? new PreferenciasLocalesDto();

        public PreferenciasLocalesDto? UltimoGuardado { get; private set; }

        public PreferenciasLocalesDto Cargar() => _datos;

        public void Guardar(PreferenciasLocalesDto preferencias)
        {
            _datos = preferencias;
            UltimoGuardado = preferencias;
        }
    }

    private sealed class ClienteAuthFalso : IClienteAutenticacionApi
    {
        public bool ServidorValido { get; set; } = true;

        public bool DebeCambiarPassword { get; set; }

        public ApiClienteException? ErrorAlIniciar { get; set; }

        public int LlamadasLogin { get; private set; }

        public int LlamadasCambioPassword { get; private set; }

        public int LlamadasLogout { get; private set; }

        public Task<bool> VerificarServidorAsync(Uri urlServidor, CancellationToken cancellationToken = default)
            => Task.FromResult(ServidorValido);

        public Task<LoginResponse> IniciarSesionAsync(
            Uri urlServidor,
            LoginRequest solicitud,
            CancellationToken cancellationToken = default)
        {
            LlamadasLogin++;

            if (ErrorAlIniciar is not null)
            {
                throw ErrorAlIniciar;
            }

            return Task.FromResult(new LoginResponse
            {
                Token = "token-valido",
                DebeCambiarPassword = DebeCambiarPassword,
                Usuario = new UsuarioDto
                {
                    Id = 1,
                    Usuario = solicitud.Usuario,
                    Nombres = "Admin Inicial",
                    Rol = "r_admin",
                    Activo = true,
                    DebeCambiarPassword = DebeCambiarPassword
                }
            });
        }

        public Task CambiarPasswordAsync(
            Uri urlServidor,
            string token,
            CambiarPasswordRequest solicitud,
            CancellationToken cancellationToken = default)
        {
            LlamadasCambioPassword++;
            return Task.CompletedTask;
        }

        public Task CerrarSesionAsync(
            Uri urlServidor,
            string token,
            CancellationToken cancellationToken = default)
        {
            LlamadasLogout++;
            return Task.CompletedTask;
        }

        public Task<UsuarioDto> ObtenerSesionActualAsync(Uri urlServidor, string token, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }
}
