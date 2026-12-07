using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.UnitTests.Desktop;

public sealed class ClienteAutenticacionApiTests
{
    private static readonly Uri BaseUrl = new("https://127.0.0.1:5246/");

    [Fact]
    public async Task VerificarServidorAceptaHealthValido()
    {
        using ClienteApi http = CrearHttp(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"status":"ok","checks":{},"duracionMs":0.5}""",
                Encoding.UTF8,
                "application/json")
        });

        ClienteAutenticacionApi cliente = new(http);
        bool valido = await cliente.VerificarServidorAsync(BaseUrl);

        Assert.True(valido);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"status":"error","checks":{}}""")]
    [InlineData(HttpStatusCode.OK, """{"mensaje":"otro servicio"}""")]
    [InlineData(HttpStatusCode.OK, "<html>no json</html>")]
    public async Task VerificarServidorRechazaRespuestasNoValidas(HttpStatusCode codigo, string cuerpo)
    {
        using ClienteApi http = CrearHttp(_ => new HttpResponseMessage(codigo)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json")
        });

        ClienteAutenticacionApi cliente = new(http);
        bool valido = await cliente.VerificarServidorAsync(BaseUrl);

        Assert.False(valido);
    }

    [Fact]
    public async Task IniciarSesionDevuelveTokenYEnviaRutaCorrecta()
    {
        string? rutaUsada = null;
        LoginResponse esperado = new()
        {
            Token = "token-opaco-123",
            DebeCambiarPassword = false,
            Usuario = new UsuarioDto
            {
                Id = 1,
                Usuario = "admin.inicial",
                Nombres = "Admin Inicial",
                Rol = "r_admin",
                Activo = true
            }
        };

        using ClienteApi http = CrearHttp(req =>
        {
            rutaUsada = req.RequestUri?.AbsolutePath;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(esperado),
                    Encoding.UTF8,
                    "application/json")
            };
        });

        ClienteAutenticacionApi cliente = new(http);
        LoginResponse respuesta = await cliente.IniciarSesionAsync(
            BaseUrl,
            new LoginRequest { Usuario = "admin.inicial", Password = "ClaveSegura2026!" });

        Assert.Equal("/auth/login", rutaUsada);
        Assert.Equal("token-opaco-123", respuesta.Token);
        Assert.Equal("admin.inicial", respuesta.Usuario.Usuario);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "credenciales_invalidas", "Usuario o contraseña incorrectos.")]
    [InlineData(HttpStatusCode.Conflict, "sesion_activa", "Ya existe una sesión activa en otro equipo.")]
    [InlineData(HttpStatusCode.Locked, "cuenta_bloqueada", "La cuenta está bloqueada temporalmente.")]
    public async Task IniciarSesionMapeaErroresDeApi(
        HttpStatusCode estado,
        string codigo,
        string mensaje)
    {
        RespuestaError error = new()
        {
            Codigo = codigo,
            Mensaje = mensaje
        };

        using ClienteApi http = CrearHttp(_ => new HttpResponseMessage(estado)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(error),
                Encoding.UTF8,
                "application/json")
        });

        ClienteAutenticacionApi cliente = new(http);
        ApiClienteException ex = await Assert.ThrowsAsync<ApiClienteException>(() =>
            cliente.IniciarSesionAsync(BaseUrl, new LoginRequest
            {
                Usuario = "admin.inicial",
                Password = "ClaveSegura2026!"
            }));

        Assert.Equal(estado, ex.EstadoHttp);
        Assert.Equal(codigo, ex.Codigo);
        Assert.Equal(mensaje, ex.Message);
    }

    [Fact]
    public async Task CambiarPasswordEnviaBearerToken()
    {
        string? esquema = null;
        string? tokenEnviado = null;
        string? rutaUsada = null;

        using ClienteApi http = CrearHttp(req =>
        {
            rutaUsada = req.RequestUri?.AbsolutePath;
            esquema = req.Headers.Authorization?.Scheme;
            tokenEnviado = req.Headers.Authorization?.Parameter;
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        ClienteAutenticacionApi cliente = new(http);
        await cliente.CambiarPasswordAsync(
            BaseUrl,
            "token-temporal",
            new CambiarPasswordRequest
            {
                PasswordActual = "Temporal2026!",
                PasswordNueva = "NuevaClaveSegura2026!"
            });

        Assert.Equal("/auth/change-password", rutaUsada);
        Assert.Equal("Bearer", esquema);
        Assert.Equal("token-temporal", tokenEnviado);
    }

    [Fact]
    public async Task ObtenerSesionActualEnviaBearerYDevuelveUsuario()
    {
        string? esquema = null;
        string? tokenEnviado = null;
        string? rutaUsada = null;

        UsuarioDto esperado = new()
        {
            Id = 2,
            Usuario = "asistente.uno",
            Nombres = "Asistente Uno",
            Rol = "r_asistente",
            Activo = true,
            SoloLectura = true
        };

        using ClienteApi http = CrearHttp(req =>
        {
            rutaUsada = req.RequestUri?.AbsolutePath;
            esquema = req.Headers.Authorization?.Scheme;
            tokenEnviado = req.Headers.Authorization?.Parameter;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(esperado),
                    Encoding.UTF8,
                    "application/json")
            };
        });

        ClienteAutenticacionApi cliente = new(http);
        UsuarioDto usuario = await cliente.ObtenerSesionActualAsync(BaseUrl, "token-activo");

        Assert.Equal("/auth/me", rutaUsada);
        Assert.Equal("Bearer", esquema);
        Assert.Equal("token-activo", tokenEnviado);
        Assert.Equal("asistente.uno", usuario.Usuario);
        Assert.True(usuario.SoloLectura);
    }

    [Fact]
    public async Task ObtenerSesionActualCon401LanzaApiClienteException()
    {
        RespuestaError error = new()
        {
            Codigo = "no_autenticado",
            Mensaje = "La sesión no es válida o ha vencido."
        };

        using ClienteApi http = CrearHttp(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(error),
                Encoding.UTF8,
                "application/json")
        });

        ClienteAutenticacionApi cliente = new(http);
        ApiClienteException ex = await Assert.ThrowsAsync<ApiClienteException>(() =>
            cliente.ObtenerSesionActualAsync(BaseUrl, "token-vencido"));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.EstadoHttp);
        Assert.Equal("no_autenticado", ex.Codigo);
    }

    [Fact]
    public async Task RechazaCredencialesHttpAntesDelTransporte()
    {
        using ClienteApi transporte = CrearHttp(_ => throw new InvalidOperationException("No debe enviar."));
        var cliente = new ClienteAutenticacionApi(transporte);

        ApiClienteException error = await Assert.ThrowsAsync<ApiClienteException>(() =>
            cliente.IniciarSesionAsync(new Uri("http://inventario.local/"), new LoginRequest()));

        Assert.Equal("destino_invalido", error.Codigo);
    }

    [Fact]
    public async Task CambioDeServidorImpideReusarElTokenEnElDestinoAnterior()
    {
        using var destinoAnterior = new CancellationTokenSource();
        destinoAnterior.Cancel();
        using ClienteApi transporte = CrearHttp(_ => throw new InvalidOperationException("No debe enviar."));
        var cliente = new ClienteAutenticacionApi(transporte, _ => destinoAnterior.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            cliente.ObtenerSesionActualAsync(BaseUrl, "token-sintetico"));
    }

    private static ClienteApi CrearHttp(Func<HttpRequestMessage, HttpResponseMessage> manejador)
        => new(new ManejadorHttpFalso(manejador), TimeSpan.FromSeconds(3));

    private sealed class ManejadorHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> manejador)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(manejador(request));
    }
}
