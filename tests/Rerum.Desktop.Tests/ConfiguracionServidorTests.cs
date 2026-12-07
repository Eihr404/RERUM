using System.IO;
using System.Text.Json;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Tests;

public sealed class ConfiguracionServidorTests
{
    [Theory]
    [InlineData("inventario.local", "inventario.local")]
    [InlineData("10.0.0.25", "10.0.0.25")]
    [InlineData("2001:db8::1", "[2001:db8::1]")]
    [InlineData("[2001:db8::1]", "[2001:db8::1]")]
    [InlineData(" localhost ", "localhost")]
    public void AdmiteNombreEIp(string entrada, string host)
    {
        Assert.True(ConfiguracionServidor.IntentarCrear(entrada, 5443, "https", out var configuracion));
        Assert.Equal($"https://{host}:5443/", configuracion.DireccionBase.AbsoluteUri);
    }

    [Theory]
    [InlineData("", 443, "https")]
    [InlineData("https://inventario.local", 443, "https")]
    [InlineData("inventario.local/health", 443, "https")]
    [InlineData("equipo@inventario.local", 443, "https")]
    [InlineData("inventario.local\\otro", 443, "https")]
    [InlineData("inventario.local?x=1", 443, "https")]
    [InlineData("inventario.local:443", 443, "https")]
    [InlineData("inventario.local", 0, "https")]
    [InlineData("inventario.local", 65536, "https")]
    [InlineData("inventario.local", 443, "ftp")]
    public void RechazaConfiguracionesInvalidas(string servidor, int puerto, string protocolo)
    {
        Assert.False(ConfiguracionServidor.IntentarCrear(servidor, puerto, protocolo, out var configuracion));
        Assert.Null(configuracion);
    }

    [Fact]
    public async Task PersisteSoloElDestinoYPermiteReemplazarlo()
    {
        using var archivo = new ArchivoConfiguracionPrueba();
        var almacen = new AlmacenConfiguracionServidor(archivo.Ruta);

        Assert.Null(await almacen.CargarAsync(CancellationToken.None));
        Assert.True(ConfiguracionServidor.IntentarCrear("inventario.local", 443, "https", out var primero));
        await almacen.GuardarAsync(primero, CancellationToken.None);
        Assert.True(ConfiguracionServidor.IntentarCrear("10.0.0.25", 8443, "https", out var segundo));
        await almacen.GuardarAsync(segundo, CancellationToken.None);

        var recuperado = await new AlmacenConfiguracionServidor(archivo.Ruta).CargarAsync(CancellationToken.None);
        Assert.Equal(segundo, recuperado);
        using JsonDocument json = JsonDocument.Parse(await File.ReadAllTextAsync(archivo.Ruta, CancellationToken.None));
        Assert.Equal("10.0.0.25", json.RootElement.GetProperty("servidor").GetString());
        Assert.Equal(8443, json.RootElement.GetProperty("puerto").GetInt32());
        Assert.Equal("https", json.RootElement.GetProperty("protocolo").GetString());
        Assert.Equal(3, json.RootElement.EnumerateObject().Count());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"servidor":"equipo","puerto":70000,"protocolo":"https"}""")]
    public async Task RechazaConfiguracionPersistidaInvalida(string json)
    {
        using var archivo = new ArchivoConfiguracionPrueba();
        await File.WriteAllTextAsync(archivo.Ruta, json, CancellationToken.None);
        var almacen = new AlmacenConfiguracionServidor(archivo.Ruta);

        await Assert.ThrowsAsync<InvalidDataException>(() => almacen.CargarAsync(CancellationToken.None));
    }

    private sealed class ArchivoConfiguracionPrueba : IDisposable
    {
        private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("rerum-conexion-test-");

        public string Ruta => Path.Combine(_carpeta.FullName, "conexion.json");

        public void Dispose()
        {
            File.Delete(Ruta);
            _carpeta.Delete();
        }
    }
}
