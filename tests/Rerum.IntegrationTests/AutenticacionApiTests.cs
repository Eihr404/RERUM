using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Seguridad;
using Rerum.Contracts.Usuarios;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;
using Rerum.Infrastructure.Persistence.Repositorios;

namespace Rerum.IntegrationTests;

public sealed class AutenticacionApiTests
{
    [Fact]
    public async Task MeSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false);
    }

    [Fact]
    public async Task MeConTokenInvalidoDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: true);
    }

    [Fact]
    public async Task LogoutSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(
            agregarToken: false,
            metodo: HttpMethod.Post,
            ruta: "/auth/logout");
    }

    [Fact]
    public async Task CambiarPasswordSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(
            agregarToken: false,
            metodo: HttpMethod.Post,
            ruta: "/auth/change-password");
    }

    [Fact]
    public async Task RevocarSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(
            agregarToken: false,
            metodo: HttpMethod.Post,
            ruta: "/auth/usuarios/1/revocar");
    }

    [Fact]
    public async Task BandejaAprobacionesSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(
            agregarToken: false,
            ruta: "/aprobaciones/pendientes");
    }

    [Fact]
    public async Task UsuariosSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false, ruta: "/usuarios");
    }

    [Fact]
    public async Task TrabajadoresSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false, ruta: "/trabajadores");
    }

    [Fact]
    public async Task PrestamosSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false, ruta: "/prestamos");
    }

    [Fact]
    public async Task HoraLimiteSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false, ruta: "/configuracion/hora-limite-prestamo");
    }

    [Fact]
    public async Task BajasSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false, ruta: "/bajas");
    }

    [Fact]
    public async Task ImportacionSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false, ruta: "/importacion/historial");
    }

    [Fact]
    public async Task RespaldosSinTokenDevuelveNoAutenticado()
    {
        await VerificarRechazoAsync(agregarToken: false, ruta: "/respaldos");
    }

    [PruebaPostgresFact]
    public async Task FlujoAutenticacionCompletoContraPostgreSqlReal()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();
        string carpeta = Path.Combine(Path.GetTempPath(), $"rerum-auth-pg-{Guid.NewGuid():N}");

        try
        {
            string cadena;
            await using (RerumDbContext db = fixture.CrearContexto())
            {
                cadena = db.Database.GetConnectionString()!;
                ServicioPassword servicioPassword = new();
                db.Usuarios.Add(new Usuario
                {
                    Cedula = "0102030405",
                    Nombres = "Admin Prueba",
                    Telefono = "0999999999",
                    Cargo = "Administrador",
                    Rol = RolUsuario.Admin,
                    Username = "admin.pg",
                    PasswordHash = servicioPassword.Generar("ClaveInicial2026!"),
                    Activo = true,
                    DebeCambiarPassword = true,
                    EsPresidente = true
                });
                await db.SaveChangesAsync();
            }

            using var https = new ServidorHttpsPruebas();
            await using WebApplication app = Program.CrearAplicacion(
            [
                $"--ConnectionStrings:Rerum={cadena}",
                $"--Archivos:Imagenes={Path.Combine(carpeta, "imagenes")}",
                $"--Archivos:Documentos={Path.Combine(carpeta, "documentos")}",
                $"--Respaldos:Carpeta={Path.Combine(carpeta, "respaldos")}"
            ], https.Configurar);

            await app.StartAsync();
            using var cliente = https.CrearCliente(app);

            var solicitud = new LoginRequest { Usuario = "admin.pg", Password = "ClaveInicial2026!" };
            Task<HttpResponseMessage> primero = cliente.PostAsJsonAsync("/auth/login", solicitud);
            Task<HttpResponseMessage> segundo = cliente.PostAsJsonAsync("/auth/login", solicitud);
            await Task.WhenAll(primero, segundo);
            using HttpResponseMessage respuestaPrimera = await primero;
            using HttpResponseMessage respuestaSegunda = await segundo;
            HttpResponseMessage loginResp = respuestaPrimera.IsSuccessStatusCode ? respuestaPrimera : respuestaSegunda;
            HttpResponseMessage rechazo = respuestaPrimera.IsSuccessStatusCode ? respuestaSegunda : respuestaPrimera;
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, rechazo.StatusCode);
            LoginResponse? login = await loginResp.Content.ReadFromJsonAsync<LoginResponse>();
            Assert.NotNull(login);
            Assert.True(login.DebeCambiarPassword);

            cliente.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", login.Token);

            using HttpResponseMessage revocarBloqueado = await cliente.PostAsync(
                "/auth/usuarios/1/revocar",
                content: null);
            Assert.Equal(HttpStatusCode.Forbidden, revocarBloqueado.StatusCode);

            using HttpResponseMessage cambioResp = await cliente.PostAsJsonAsync(
                "/auth/change-password",
                new CambiarPasswordRequest
                {
                    PasswordActual = "ClaveInicial2026!",
                    PasswordNueva = "ClaveDefinitiva2026!"
                });
            Assert.Equal(HttpStatusCode.NoContent, cambioResp.StatusCode);

            using HttpResponseMessage meResp = await cliente.GetAsync("/auth/me");
            Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);

            using HttpResponseMessage logoutResp = await cliente.PostAsync("/auth/logout", content: null);
            Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);

            using HttpResponseMessage meTrasLogout = await cliente.GetAsync("/auth/me");
            Assert.Equal(HttpStatusCode.Unauthorized, meTrasLogout.StatusCode);

            await app.StopAsync();
        }
        finally
        {
            if (Directory.Exists(carpeta))
            {
                Directory.Delete(carpeta, recursive: true);
            }

            await fixture.DisposeAsync();
        }
    }

    [PruebaPostgresFact]
    public async Task ActividadConLecturaAnteriorNoReabreSesionRevocada()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();
        try
        {
            var ahora = DateTimeOffset.UtcNow;
            var cuenta = new Usuario
            {
                Cedula = "0102030405",
                Nombres = "Cuenta de prueba",
                Telefono = "0999999999",
                Cargo = "Pruebas",
                Username = "concurrencia.pg",
                PasswordHash = new ServicioPassword().Generar("ClaveSintetica2026!"),
                Activo = true,
                Rol = RolUsuario.Admin
            };
            await using var lector = fixture.CrearContexto();
            var sesion = new SesionUsuario
            {
                Id = Guid.NewGuid(),
                Usuario = cuenta,
                TokenHash = new GeneradorTokenSesion().CalcularHash("token-sintetico"),
                FechaInicio = ahora.AddMinutes(-10),
                UltimaActividad = ahora.AddMinutes(-5),
                Estado = EstadoSesion.Activa
            };
            lector.Sesiones.Add(sesion);
            await lector.SaveChangesAsync();
            var repositorio = new SesionRepositorio(lector);

            await using (var escritor = fixture.CrearContexto())
            {
                var revocador = new SesionRepositorio(escritor);
                Assert.Equal(1, await revocador.RevocarActivasAsync(cuenta.Id, ahora));
            }

            Assert.False(await repositorio.RegistrarActividadActivaAsync(
                sesion.Id, ahora.AddSeconds(1), ahora.AddHours(-8), ahora.AddMinutes(-30)));
            await using var comprobacion = fixture.CrearContexto();
            var persistida = await comprobacion.Sesiones.SingleAsync(entidad => entidad.Id == sesion.Id);
            Assert.Equal(EstadoSesion.Revocada, persistida.Estado);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    private static async Task VerificarRechazoAsync(
        bool agregarToken,
        HttpMethod? metodo = null,
        string ruta = "/auth/me")
    {
        string carpeta = Path.Combine(Path.GetTempPath(), $"rerum-auth-{Guid.NewGuid():N}");
        try
        {
            using var https = new ServidorHttpsPruebas();
            await using WebApplication app = Program.CrearAplicacion(
            [
                "--ConnectionStrings:Rerum=",
                $"--Archivos:Imagenes={Path.Combine(carpeta, "imagenes")}",
                $"--Archivos:Documentos={Path.Combine(carpeta, "documentos")}",
                $"--Respaldos:Carpeta={Path.Combine(carpeta, "respaldos")}"
            ], https.Configurar);

            await app.StartAsync();
            using var cliente = https.CrearCliente(app);

            if (agregarToken)
            {
                cliente.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", "token-invalido");
            }

            using HttpResponseMessage respuesta = await cliente.SendAsync(
                new HttpRequestMessage(metodo ?? HttpMethod.Get, ruta));

            Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
            Assert.Contains(
                "Bearer",
                respuesta.Headers.WwwAuthenticate.ToString(),
                StringComparison.Ordinal);

            using JsonDocument documento = JsonDocument.Parse(
                await respuesta.Content.ReadAsStringAsync());
            Assert.Equal(
                "no_autenticado",
                documento.RootElement.GetProperty("codigo").GetString());

            await app.StopAsync();
        }
        finally
        {
            if (Directory.Exists(carpeta))
            {
                Directory.Delete(carpeta, recursive: true);
            }
        }
    }
}
