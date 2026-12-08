using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rerum.Contracts.Comun;

namespace Rerum.IntegrationTests;

public sealed class ErroresApiTests
{
    [Fact]
    public async Task ProduccionRespondeConCodigoSeguroYCorrelacionCompartidaConLog()
    {
        using var carpeta = new CarpetaTemporal();
        using var https = new ServidorHttpsPruebas();
        var captura = new CapturaCorrelacion();
        await using var app = Program.CrearAplicacion(
        [
            "--ConnectionStrings:Rerum=",
            $"--Archivos:Imagenes={Path.Combine(carpeta.Ruta, "imagenes")}",
            $"--Archivos:Documentos={Path.Combine(carpeta.Ruta, "documentos")}",
            $"--Respaldos:Carpeta={Path.Combine(carpeta.Ruta, "respaldos")}"
        ], https.Configurar);
        app.Services.GetRequiredService<ILoggerFactory>().AddProvider(captura);
        app.MapGet("/prueba-error", (Func<IResult>)(() => throw new InvalidOperationException("interno-sintetico")));
        await app.StartAsync();
        using var cliente = https.CrearCliente(app);

        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/prueba-error");
        solicitud.Headers.Add("X-Correlation-ID", "aportado-por-cliente");
        using var respuesta = await cliente.SendAsync(solicitud);
        Assert.Equal(HttpStatusCode.InternalServerError, respuesta.StatusCode);
        string correlacion = Assert.Single(respuesta.Headers.GetValues("X-Correlation-ID"));
        var error = await respuesta.Content.ReadFromJsonAsync<RespuestaError>();
        Assert.NotNull(error);
        Assert.Equal(500, error.Estado);
        Assert.Equal("error_interno", error.Codigo);
        Assert.Equal(correlacion, error.Traza);
        Assert.NotEqual("aportado-por-cliente", correlacion);
        Assert.DoesNotContain("interno-sintetico", await respuesta.Content.ReadAsStringAsync());
        Assert.Equal(correlacion, await captura.Correlacion.Task.WaitAsync(TimeSpan.FromSeconds(5)));

        using var ausente = await cliente.GetAsync("/no-existe-prueba");
        Assert.Equal(HttpStatusCode.NotFound, ausente.StatusCode);
        Assert.Equal("no_encontrado", (await ausente.Content.ReadFromJsonAsync<RespuestaError>())?.Codigo);
    }

    private sealed class CarpetaTemporal : IDisposable
    {
        private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("rerum-errores-");
        public string Ruta => _carpeta.FullName;
        public void Dispose() => _carpeta.Delete(recursive: true);
    }

    private sealed class CapturaCorrelacion : ILoggerProvider, ISupportExternalScope
    {
        private IExternalScopeProvider _alcances = new LoggerExternalScopeProvider();
        public TaskCompletionSource<string> Correlacion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _alcances = scopeProvider;
        public ILogger CreateLogger(string categoryName) => new Capturador(this);
        public void Dispose()
        {
        }

        private sealed class Capturador(CapturaCorrelacion proveedor) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (eventId.Id == 1500)
                {
                    proveedor._alcances.ForEachScope(static (alcance, correlacion) =>
                    {
                        if (alcance is IReadOnlyDictionary<string, object?> datos
                            && datos.TryGetValue("Correlacion", out var valor) && valor is string texto)
                        {
                            correlacion.TrySetResult(texto);
                        }
                    }, proveedor.Correlacion);
                }
            }
        }
    }
}
