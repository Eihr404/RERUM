using System.Net;
using System.Net.Http;
using System.Text;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Modules.Trabajadores.Services;
using Rerum.Desktop.Services;

namespace Rerum.UnitTests.Desktop;

public sealed class ClienteTrabajadoresApiTests
{
    [Fact]
    public async Task ListarCodificaFiltrosYEnviaTokenDeSesion()
    {
        HttpRequestMessage? enviada = null;
        using Rerum.Desktop.Services.Conexion.ClienteApi http = CrearCliente(new Handler((solicitud, _) =>
        {
            enviada = solicitud;
            return Task.FromResult(Json(
                HttpStatusCode.OK,
                "[{\"id\":9,\"idAreaTrabajo\":2,\"areaTrabajo\":\"Bodega\",\"identificacion\":\"ABC-01\",\"nombres\":\"María Ayala\",\"contacto\":\"0999999999\",\"activo\":true}]"));
        }));
        ClienteTrabajadoresApi cliente = new(http);

        IReadOnlyList<TrabajadorDto> resultado = await cliente.ListarAsync(
            new Uri("https://servidor.local/"), "token-sesion", "María Ayala", 2, true);

        Assert.Single(resultado);
        Assert.Equal("María Ayala", resultado[0].Nombres);
        Assert.Equal("Bearer", enviada?.Headers.Authorization?.Scheme);
        Assert.Equal("token-sesion", enviada?.Headers.Authorization?.Parameter);
        Assert.Equal("/trabajadores", enviada?.RequestUri?.AbsolutePath);
        Assert.Contains("buscar=Mar%C3%ADa%20Ayala", enviada?.RequestUri?.Query, StringComparison.Ordinal);
        Assert.Contains("idArea=2", enviada?.RequestUri?.Query, StringComparison.Ordinal);
        Assert.Contains("activo=true", enviada?.RequestUri?.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListarAreasConsultaRutaProtegida()
    {
        HttpRequestMessage? enviada = null;
        using Rerum.Desktop.Services.Conexion.ClienteApi http = CrearCliente(new Handler((solicitud, _) =>
        {
            enviada = solicitud;
            return Task.FromResult(Json(HttpStatusCode.OK, "[{\"id\":3,\"nombre\":\"Mantenimiento\"}]"));
        }));
        ClienteTrabajadoresApi cliente = new(http);

        IReadOnlyList<AreaTrabajoDto> areas = await cliente.ListarAreasAsync(
            new Uri("https://servidor.local"), "token-sesion");

        Assert.Equal("Mantenimiento", Assert.Single(areas).Nombre);
        Assert.Equal("/trabajadores/areas", enviada?.RequestUri?.AbsolutePath);
        Assert.Equal("token-sesion", enviada?.Headers.Authorization?.Parameter);
    }

    [Theory]
    [InlineData("POST", "/trabajadores")]
    [InlineData("PUT", "/trabajadores/9")]
    public async Task GuardarEnviaCamposYMetodoCorrectos(string metodo, string ruta)
    {
        HttpRequestMessage? enviada = null;
        using Rerum.Desktop.Services.Conexion.ClienteApi http = CrearCliente(new Handler(async (solicitud, token) =>
        {
            enviada = solicitud;
            string cuerpo = await solicitud.Content!.ReadAsStringAsync(token);
            Assert.Contains("\"identificacion\":\"ABC-01\"", cuerpo, StringComparison.Ordinal);
            Assert.Contains("\"idAreaTrabajo\":3", cuerpo, StringComparison.Ordinal);
            return Json(HttpStatusCode.OK,
                "{\"id\":9,\"idAreaTrabajo\":3,\"areaTrabajo\":\"Mantenimiento\",\"identificacion\":\"ABC-01\",\"nombres\":\"María Ayala\",\"contacto\":\"0999999999\",\"activo\":true}");
        }));
        ClienteTrabajadoresApi cliente = new(http);
        GuardarTrabajadorRequest solicitud = new()
        {
            IdAreaTrabajo = 3,
            Identificacion = "ABC-01",
            Nombres = "María Ayala",
            Contacto = "0999999999",
            Activo = true
        };

        TrabajadorDto resultado = metodo == "POST"
            ? await cliente.CrearAsync(new Uri("https://servidor.local"), "token", solicitud)
            : await cliente.ActualizarAsync(new Uri("https://servidor.local"), "token", 9, solicitud);

        Assert.Equal(9, resultado.Id);
        Assert.Equal(metodo, enviada?.Method.Method);
        Assert.Equal(ruta, enviada?.RequestUri?.AbsolutePath);
        Assert.Equal("token", enviada?.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task ErrorDePermisoConservaRespuestaDeLaApi()
    {
        using Rerum.Desktop.Services.Conexion.ClienteApi http = CrearCliente(new Handler((_, _) => Task.FromResult(Json(
            HttpStatusCode.Forbidden,
            "{\"codigo\":\"acceso_denegado\",\"mensaje\":\"Solo el Administrador puede modificar trabajadores.\"}"))));
        ClienteTrabajadoresApi cliente = new(http);

        ApiClienteException error = await Assert.ThrowsAsync<ApiClienteException>(() => cliente.CrearAsync(
            new Uri("https://servidor.local"),
            "token",
            new GuardarTrabajadorRequest()));

        Assert.Equal(HttpStatusCode.Forbidden, error.EstadoHttp);
        Assert.Equal("acceso_denegado", error.Codigo);
        Assert.Contains("Administrador", error.Message, StringComparison.Ordinal);
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, string cuerpo)
        => new(estado)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json")
        };

    private static Rerum.Desktop.Services.Conexion.ClienteApi CrearCliente(HttpMessageHandler handler)
        => new(handler, TimeSpan.FromSeconds(5));

    private sealed class Handler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> enviar) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => enviar(request, cancellationToken);
    }
}
