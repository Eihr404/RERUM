using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Configuration;
using Rerum.Application.Respaldos;
using Rerum.Server.Configuration;
using Rerum.Server.Endpoints;

namespace Rerum.IntegrationTests;

public sealed class CapturaF4Tests
{
    [Fact]
    public async Task DrenaEscriturasRechazaDuplicadosYLiberaTrasFallo()
    {
        var ventana = new VentanaRespaldo();
        TaskCompletionSource escrituraAdmitida = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource terminarEscritura = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task escritura = ventana.EjecutarAsync(Peticion("POST"), async _ =>
        {
            escrituraAdmitida.SetResult();
            await terminarEscritura.Task;
        });
        await escrituraAdmitida.Task;
        Task ensayo = ventana.EjecutarAsync(Peticion("POST", captura: true),
            _ => throw new IOException("fallo sintético"));
        try
        {
            Assert.False(ensayo.IsCompleted);
            foreach (bool captura in new[] { false, true })
            {
                HttpContext rechazada = Peticion("POST", captura);
                await ventana.EjecutarAsync(rechazada, _ => throw new InvalidOperationException("No debía admitirse"));
                Assert.Equal(503, rechazada.Response.StatusCode);
            }

            bool lectura = false;
            await ventana.EjecutarAsync(Peticion("GET"), _ =>
            {
                lectura = true;
                return Task.CompletedTask;
            });
            Assert.True(lectura);
        }
        finally
        {
            terminarEscritura.SetResult();
            await escritura;
        }

        await Assert.ThrowsAsync<IOException>(() => ensayo);
        bool nueva = false;
        await ventana.EjecutarAsync(Peticion("POST"), _ =>
        {
            nueva = true;
            return Task.CompletedTask;
        });
        Assert.True(nueva);
    }

    [Fact]
    public void RetencionSimuladaConservaLaUltimaCopiaValidaYLosArchivosDudosos()
    {
        var ahora = new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);
        RespaldoResultado Registro(int id, int dias, bool disponible = true, bool valido = true, string ext = ".zip")
            => new(id, id, $"respaldo{id}{ext}", "", ahora.AddDays(-dias), 42, null, null, valido)
            { Disponible = disponible };

        RespaldoResultado[] historial =
        [
            Registro(3, 31), Registro(2, 32), Registro(1, 40, disponible: false),
            Registro(4, 42, valido: false), Registro(5, 43, ext: ".dump")
        ];
        Assert.Equal("respaldo2.zip", Assert.Single(RespaldosEndpoints.SeleccionarCandidatos(historial, ahora, 30)));
    }

    [Fact]
    public void ConfiguracionRecuperableUsaSoloLosCamposPermitidos()
    {
        IConfiguration configuracion = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Rerum"] = "valor-sintetico-privado",
                ["Kestrel:Certificates:Default:Password"] = "valor-sintetico-privado",
                ["BajaFisica:Horas"] = "24"
            }).Build();

        var recuperable = CapturaIntegral.PrepararConfiguracion(configuracion, new RespaldosOptions(),
            new CapturaIntegral.InventarioCaptura(1, 2, 3, 4, 5, 6, 7, 8));
        Assert.Equal(24, recuperable.BajaHoras);
        Assert.DoesNotContain("valor-sintetico-privado", JsonSerializer.Serialize(recuperable), StringComparison.Ordinal);
    }

    private static DefaultHttpContext Peticion(string metodo, bool captura = false)
    {
        var contexto = new DefaultHttpContext();
        contexto.RequestServices = new ServiceCollection().BuildServiceProvider();
        contexto.Request.Method = metodo;
        contexto.Response.Body = new MemoryStream();
        if (captura)
        {
            contexto.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new CapturaExclusiva()), "captura"));
        }

        return contexto;
    }
}
