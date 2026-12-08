using System.Net;
using System.Net.Http;
using System.Text.Json;
using Rerum.Desktop.Modules.Prestamos.Services;

namespace Rerum.Desktop.Tests;

public sealed class ClientePrestamosApiTests
{
    [Fact]
    public async Task ListaEnviaTokenYFiltrosEnFormatoIso()
    {
        using HttpClient http = new(new Handler(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("token-sintetico", request.Headers.Authorization?.Parameter);
            Assert.Equal("estado=atrasado&idTrabajador=12&codigo=SL1-ADM-01&desde=2026-12-01&hasta=2026-12-31&idCategoria=4",
                request.RequestUri?.Query.TrimStart('?'));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") });
        }));

        ClientePrestamosApi api = new(http);
        IReadOnlyList<Rerum.Contracts.Prestamos.PrestamoDto> resultado = await api.ListarAsync(
            new Uri("https://rerum.local/"), "token-sintetico", "atrasado", 12, "SL1-ADM-01",
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), 4);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task CrearSerializaElContratoEnLaRutaDePrestamos()
    {
        using HttpClient http = new(new Handler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://rerum.local/prestamos", request.RequestUri?.AbsoluteUri);
            using JsonDocument body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(8, body.RootElement.GetProperty("idTrabajador").GetInt32());
            Assert.Equal("ACT-008", body.RootElement.GetProperty("detalles")[0].GetProperty("codigoBarras").GetString());
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("""{"id":1,"trabajador":"Trabajador","detalles":[]}""")
            };
        }));

        ClientePrestamosApi api = new(http);
        Rerum.Contracts.Prestamos.PrestamoDto creado = await api.CrearAsync(
            new Uri("https://rerum.local"), "token-sintetico", new Rerum.Contracts.Prestamos.CrearPrestamoRequest
            {
                IdTrabajador = 8,
                Detalles = [new Rerum.Contracts.Prestamos.DetallePrestamoRequest { CodigoBarras = "ACT-008" }]
            });

        Assert.Equal(1, creado.Id);
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request);
    }
}
