using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Abstractions;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

[Collection(nameof(HealthCheckApiTests))]
public sealed class HealthCheckApiTests
{
    private static readonly string[] PropiedadesRespuesta = ["checks", "duracionMs", "status"];

    [PruebaPostgresFact]
    public async Task PostgreSqlDisponibleDevuelveOk()
    {
        var fixture = new BaseDatosFixture();
        try
        {
            await fixture.InitializeAsync();
            await VerificarApiAsync(fixture.CadenaConexionPrueba, HttpStatusCode.OK, "Healthy");
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Host=127.0.0.1;Port=1;Database=rerum_prueba_inaccesible;Username=prueba;Timeout=1")]
    public async Task PostgreSqlNoDisponibleMantieneVivaLaApi(string cadena)
    {
        await VerificarApiAsync(cadena, HttpStatusCode.ServiceUnavailable, "Unhealthy");
    }

    private static async Task VerificarApiAsync(
        string cadena,
        HttpStatusCode estadoEsperado,
        string estadoPostgreSql)
    {
        string carpeta = Path.Combine(Path.GetTempPath(), $"rerum-health-{Guid.NewGuid():N}");
        try
        {
            using var https = new ServidorHttpsPruebas();
            await using WebApplication app = Program.CrearAplicacion(
            [
                $"--ConnectionStrings:Rerum={cadena}",
                $"--Archivos:Imagenes={Path.Combine(carpeta, "imagenes")}",
                $"--Archivos:Documentos={Path.Combine(carpeta, "documentos")}",
                $"--Respaldos:Carpeta={Path.Combine(carpeta, "respaldos")}"
            ], https.Configurar);

            if (cadena.Length > 0)
            {
                await using var alcance = app.Services.CreateAsyncScope();
                var servicios = alcance.ServiceProvider;
                var contexto = servicios.GetRequiredService<RerumDbContext>();
                Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", contexto.Database.ProviderName);
                Assert.True(cadena == contexto.Database.GetConnectionString(),
                    "El contexto debe usar la conexión configurada.");
                Assert.Same(contexto, servicios.GetRequiredService<RerumDbContext>());
                var unidad = servicios.GetRequiredService<IUnidadDeTrabajo>();
                Assert.Same(unidad, servicios.GetRequiredService<IUnidadDeTrabajo>());
                Assert.Same(unidad.Productos, unidad.Productos);
                Assert.NotNull(servicios.GetRequiredService<InterceptorAuditoria>());
                var auditoria = servicios.GetRequiredService<IContextoAuditoria>();
                Assert.Same(auditoria, servicios.GetRequiredService<ContextoAuditoria>());
                Assert.Null(auditoria.IdUsuario);
            }

            await app.StartAsync();
            using var cliente = https.CrearCliente(app);
            await VerificarRespuestaAsync(cliente, "/health", HttpStatusCode.OK, null);
            await VerificarRespuestaAsync(cliente, "/health/ready", estadoEsperado, estadoPostgreSql);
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

    private static async Task VerificarRespuestaAsync(
        HttpClient cliente, string ruta, HttpStatusCode estadoEsperado, string? estadoPostgreSql)
    {
        using HttpResponseMessage respuesta = await cliente.GetAsync(ruta);
        Assert.Equal(estadoEsperado, respuesta.StatusCode);
        using JsonDocument informe = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        JsonElement raiz = informe.RootElement;
        Assert.Equal(
            PropiedadesRespuesta,
            raiz.EnumerateObject().Select(propiedad => propiedad.Name).Order(StringComparer.Ordinal));
        Assert.Equal(estadoEsperado == HttpStatusCode.OK ? "ok" : "error", raiz.GetProperty("status").GetString());
        JsonElement checks = raiz.GetProperty("checks");
        if (estadoPostgreSql is null)
        {
            Assert.Empty(checks.EnumerateObject());
        }
        else
        {
            JsonProperty postgres = Assert.Single(checks.EnumerateObject());
            Assert.Equal("postgresql", postgres.Name);
            Assert.Equal(estadoPostgreSql, postgres.Value.GetString());
        }
    }
}

[CollectionDefinition(nameof(HealthCheckApiTests), DisableParallelization = true)]
public sealed class ColeccionHealthCheckApi;
