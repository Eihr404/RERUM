using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;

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

    private static async Task VerificarRechazoAsync(
        bool agregarToken,
        HttpMethod? metodo = null,
        string ruta = "/auth/me")
    {
        string carpeta = Path.Combine(Path.GetTempPath(), $"rerum-auth-{Guid.NewGuid():N}");
        try
        {
            await using WebApplication app = Program.CrearAplicacion(
            [
                "--urls=http://127.0.0.1:0",
                "--ConnectionStrings:Rerum=",
                $"--Archivos:Imagenes={Path.Combine(carpeta, "imagenes")}",
                $"--Archivos:Documentos={Path.Combine(carpeta, "documentos")}",
                $"--Respaldos:Carpeta={Path.Combine(carpeta, "respaldos")}"
            ]);

            await app.StartAsync();
            using var cliente = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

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
