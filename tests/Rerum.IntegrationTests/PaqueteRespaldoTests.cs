using System.IO;
using System.IO.Compression;
using Rerum.Infrastructure.Respaldos;

namespace Rerum.IntegrationTests;

public sealed class PaqueteRespaldoTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("faltante")]
    [InlineData("corrupto")]
    [InlineData("adicional")]
    [InlineData("duplicado")]
    public async Task CompruebaIntegridadArchivosYColisiones(string? defecto)
    {
        DirectoryInfo carpeta = Directory.CreateTempSubdirectory("rerum-paquete-");
        try
        {
            string dump = Path.Combine(carpeta.FullName, "sintetico.dump");
            string config = Path.Combine(carpeta.FullName, "recuperacion.json");
            string paquete = Path.Combine(carpeta.FullName, "sintetico.zip");
            await File.WriteAllTextAsync(dump, "12345");
            await File.WriteAllTextAsync(config, "{}");
            await PaqueteRespaldo.CrearAsync(paquete, new Dictionary<string, string>
            {
                [PaqueteRespaldo.Volcado] = dump,
                [PaqueteRespaldo.Configuracion] = config
            }, "1.2.3", "17.0", DateTimeOffset.UtcNow, CancellationToken.None);

            if (defecto is not null)
            {
                using var modificar = ZipFile.Open(paquete, ZipArchiveMode.Update);
                if (defecto is "faltante" or "corrupto")
                {
                    modificar.GetEntry(PaqueteRespaldo.Volcado)!.Delete();
                }

                if (defecto == "corrupto")
                {
                    await using Stream entrada = modificar.CreateEntry(PaqueteRespaldo.Volcado).Open();
                    await entrada.WriteAsync("54321"u8.ToArray());
                }

                if (defecto is "adicional" or "duplicado")
                {
                    modificar.CreateEntry(defecto == "adicional" ? "no-declarado.txt" : PaqueteRespaldo.Volcado.ToUpperInvariant());
                }
            }

            await using FileStream archivo = File.OpenRead(paquete);
            if (defecto is null)
            {
                ManifiestoRespaldo manifiesto = await PaqueteRespaldo.VerificarAsync(archivo, CancellationToken.None);
                Assert.Equal(1, manifiesto.Formato);
                Assert.Equal(2, manifiesto.Archivos.Count);
                Assert.All(manifiesto.Archivos, item => Assert.Equal(64, item.Sha256.Length));
            }
            else
            {
                await Assert.ThrowsAsync<InvalidDataException>(() =>
                    PaqueteRespaldo.VerificarAsync(archivo, CancellationToken.None));
            }
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("/etc/passwd")]
    [InlineData("imagenes/../privado")]
    [InlineData("documentos/CON.txt")]
    public async Task RechazaRutasNoPortablesAntesDeAbrirArchivos(string ruta)
    {
        Exception? error = await Record.ExceptionAsync(() => PaqueteRespaldo.CrearAsync("no-se-crea.zip", new Dictionary<string, string>
        {
            [PaqueteRespaldo.Volcado] = "",
            [PaqueteRespaldo.Configuracion] = "",
            [ruta] = ""
        }, "1", "17", DateTimeOffset.UtcNow, CancellationToken.None));
        Assert.True(error is InvalidDataException or Rerum.Domain.Comun.ReglaNegocioException);
    }
}
