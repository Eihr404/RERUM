using System.Net;
using System.Net.Http;
using System.Text.Json;
using Rerum.Desktop.Modules.Prestamos.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Tests;

public sealed class ClientePrestamosApiTests
{
    [Fact]
    public async Task ListaEnviaTokenYFiltrosEnFormatoIso()
    {
        using ClienteApi http = new(new Handler(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/prestamos", request.RequestUri?.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("token-sintetico", request.Headers.Authorization?.Parameter);
            Assert.Equal("estado=atrasado&idTrabajador=12&codigo=SL1-ADM-01&desde=2026-12-01&hasta=2026-12-31&idCategoria=4",
                request.RequestUri?.Query.TrimStart('?'));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]", System.Text.Encoding.UTF8, "application/json") });
        }), TimeSpan.FromSeconds(10));

        ClientePrestamosApi api = new(new ClienteModuloApi(http));
        IReadOnlyList<Rerum.Contracts.Prestamos.PrestamoDto> resultado = await api.ListarAsync(
            new Uri("https://rerum.local/"), "token-sintetico", "atrasado", 12, "SL1-ADM-01",
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), 4);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task CrearSerializaElContratoEnLaRutaDePrestamos()
    {
        using ClienteApi http = new(new Handler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://rerum.local/prestamos", request.RequestUri?.AbsoluteUri);
            using JsonDocument body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(8, body.RootElement.GetProperty("idTrabajador").GetInt32());
            Assert.Equal("ACT-008", body.RootElement.GetProperty("detalles")[0].GetProperty("codigoBarras").GetString());
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("""{"id":1,"trabajador":"Trabajador","detalles":[]}""", System.Text.Encoding.UTF8, "application/json")
            };
        }), TimeSpan.FromSeconds(10));

        ClientePrestamosApi api = new(new ClienteModuloApi(http));
        Rerum.Contracts.Prestamos.PrestamoDto creado = await api.CrearAsync(
            new Uri("https://rerum.local"), "token-sintetico", new Rerum.Contracts.Prestamos.CrearPrestamoRequest
            {
                IdTrabajador = 8,
                Detalles = [new Rerum.Contracts.Prestamos.DetallePrestamoRequest { CodigoBarras = "ACT-008" }]
            });

        Assert.Equal(1, creado.Id);
    }

    [Fact]
    public async Task AltaConDocumentoAnteConexionInterrumpidaPideConsultarHistorialSinReintento()
    {
        int envios = 0;
        using ClienteApi cliente = new(new Handler(_ =>
        {
            envios++;
            throw new HttpRequestException("Conexión interrumpida en prueba.");
        }), TimeSpan.FromSeconds(10));
        var api = new ClientePrestamosApi(new ClienteModuloApi(cliente));
        var solicitud = new Rerum.Contracts.Prestamos.CrearPrestamoRequest
        {
            IdTrabajador = 1,
            Archivo = new("acta.pdf", "%PDF-"u8.ToArray())
        };
        var error = await Assert.ThrowsAsync<Rerum.Desktop.Services.ApiClienteException>(() =>
            api.CrearAsync(new Uri("https://rerum.local"), "token-sintetico", solicitud));
        Assert.Contains("Consulte el historial", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, envios);
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request);
    }
}
