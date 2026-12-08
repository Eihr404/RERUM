using System.Net;
using System.Net.Http;
using System.Text;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Usuarios.Services;
using Rerum.Desktop.Services;

namespace Rerum.UnitTests.Desktop;

public sealed class ClienteUsuariosApiTests
{
    [Fact]
    public async Task ListarAplicaFiltrosCodificadosYTokenDeSesion()
    {
        HttpRequestMessage? enviada = null;
        using Rerum.Desktop.Services.Conexion.ClienteApi http = CrearCliente(new Handler((solicitud, _) =>
        {
            enviada = solicitud;
            return Task.FromResult(Json(HttpStatusCode.OK, "[{\"id\":4,\"nombres\":\"María Ayala\",\"rol\":\"r_asistente\"}]"));
        }));
        ClienteUsuariosApi cliente = new(http);

        IReadOnlyList<UsuarioDto> resultado = await cliente.ListarAsync(
            new Uri("https://servidor.local/"), "token-sesion", "María Ayala", "r_asistente", true);

        Assert.Single(resultado);
        Assert.Equal(4, resultado[0].Id);
        Assert.Equal("Bearer", enviada?.Headers.Authorization?.Scheme);
        Assert.Equal("token-sesion", enviada?.Headers.Authorization?.Parameter);
        Assert.Contains("nombre=Mar%C3%ADa%20Ayala", enviada?.RequestUri?.Query, StringComparison.Ordinal);
        Assert.Contains("rol=r_asistente", enviada?.RequestUri?.Query, StringComparison.Ordinal);
        Assert.Contains("activo=true", enviada?.RequestUri?.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RestablecerPasswordUsaPostProtegidoYNoDevuelvePassword()
    {
        HttpRequestMessage? enviada = null;
        using Rerum.Desktop.Services.Conexion.ClienteApi http = CrearCliente(new Handler(async (solicitud, token) =>
        {
            enviada = solicitud;
            string cuerpo = await solicitud.Content!.ReadAsStringAsync(token);
            Assert.Contains("ClaveTemporal2026!", cuerpo, StringComparison.Ordinal);
            return Json(HttpStatusCode.NoContent, string.Empty);
        }));
        ClienteUsuariosApi cliente = new(http);

        await cliente.RestablecerPasswordAsync(
            new Uri("https://servidor.local"),
            "token-sesion",
            12,
            new RestablecerPasswordUsuarioRequest { PasswordTemporal = "ClaveTemporal2026!" });

        Assert.Equal(HttpMethod.Post, enviada?.Method);
        Assert.EndsWith("/usuarios/12/restablecer-password", enviada?.RequestUri?.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("token-sesion", enviada?.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task ErrorDePermisoSePropagaConCodigoDeApi()
    {
        using Rerum.Desktop.Services.Conexion.ClienteApi http = CrearCliente(new Handler((_, _) => Task.FromResult(Json(
            HttpStatusCode.Forbidden,
            "{\"codigo\":\"forbidden\",\"mensaje\":\"No tiene permiso.\"}"))));
        ClienteUsuariosApi cliente = new(http);

        ApiClienteException error = await Assert.ThrowsAsync<ApiClienteException>(() => cliente.ListarAsync(
            new Uri("https://servidor.local"), "token", null, null, null));

        Assert.Equal(HttpStatusCode.Forbidden, error.EstadoHttp);
        Assert.Equal("forbidden", error.Codigo);
        Assert.Equal("No tiene permiso.", error.Message);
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
