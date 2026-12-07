using System.Net.Http;
using System.Net.Security;
using Microsoft.AspNetCore.Builder;

namespace Rerum.IntegrationTests;

public sealed class ValidacionTlsPruebas
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TransporteEstandarRechazaCertificadoSintetico(bool nombreIncorrecto)
    {
        using var servidor = new ServidorHttpsPruebas();
        var builder = WebApplication.CreateBuilder();
        servidor.Configurar(builder);
        await using var app = builder.Build();
        await app.StartAsync();

        var destino = new UriBuilder(app.Urls.Single());
        if (nombreIncorrecto)
        {
            destino.Host = "localhost";
        }

        using var cliente = new HttpClient(new SocketsHttpHandler { UseProxy = false });
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => cliente.GetAsync(destino.Uri));
        Assert.Equal(HttpRequestError.SecureConnectionError, error.HttpRequestError);

        // Observar el motivo sin permitir jamás que esta conexión de diagnóstico continúe.
        SslPolicyErrors? motivos = null;
        using var diagnostico = new HttpClient(new HttpClientHandler
        {
            UseProxy = false,
            ServerCertificateCustomValidationCallback = (_, _, _, errores) =>
            {
                motivos = errores;
                return false;
            }
        });
        await Assert.ThrowsAsync<HttpRequestException>(() => diagnostico.GetAsync(destino.Uri));
        Assert.NotNull(motivos);
        Assert.True(motivos.Value.HasFlag(SslPolicyErrors.RemoteCertificateChainErrors));
        Assert.Equal(nombreIncorrecto, motivos.Value.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch));
    }
}
