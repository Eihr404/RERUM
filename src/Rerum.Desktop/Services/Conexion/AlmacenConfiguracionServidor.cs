using System.IO;
using System.Text.Json;

namespace Rerum.Desktop.Services.Conexion;

internal sealed class AlmacenConfiguracionServidor(string ruta)
{
    private const int TamanoMaximo = 4096;
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static AlmacenConfiguracionServidor CrearLocal()
        => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Rerum", "conexion.json"));

    public async Task<ConfiguracionServidor?> CargarAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var archivo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: TamanoMaximo, useAsync: true);
            if (archivo.Length > TamanoMaximo)
            {
                throw new InvalidDataException("El archivo de conexión excede el tamaño permitido.");
            }

            DatosServidor? datos = await JsonSerializer.DeserializeAsync<DatosServidor>(archivo, Opciones, cancellationToken);
            return datos is not null
                && ConfiguracionServidor.IntentarCrear(datos.Servidor, datos.Puerto, datos.Protocolo, out var configuracion)
                ? configuracion
                : throw new InvalidDataException("La configuración local del servidor es inválida.");
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("La configuración local del servidor es inválida.", ex);
        }
    }

    public async Task GuardarAsync(ConfiguracionServidor configuracion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        string carpeta = Path.GetDirectoryName(ruta)!;
        Directory.CreateDirectory(carpeta);
        string temporal = Path.Combine(carpeta, $"conexion-{Guid.NewGuid():N}.tmp");
        try
        {
            var uri = configuracion.DireccionBase;
            var datos = new DatosServidor(uri.IdnHost, uri.Port, uri.Scheme);
            await using (var archivo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: TamanoMaximo, useAsync: true))
            {
                await JsonSerializer.SerializeAsync(archivo, datos, Opciones, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    private sealed record DatosServidor(string Servidor, int Puerto, string Protocolo);
}
