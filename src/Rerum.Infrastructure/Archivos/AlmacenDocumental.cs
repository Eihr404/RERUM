using System.IO.Compression;
using System.Text;
using Rerum.Application.Catalogos;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Domain.ValueObjects;

namespace Rerum.Infrastructure.Archivos;

public sealed class AlmacenDocumental(RutasServidor rutas, IComprobadorArchivos archivos, int maximoBytes) : IAlmacenDocumental
{
    public const int MaximoAbsolutoBytes = 10 * 1024 * 1024;

    private static readonly byte[] FirmaPng = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] FirmaJpeg = [255, 216, 255];
    private static readonly byte[] FirmaOle = [208, 207, 17, 224, 161, 177, 26, 225];

    public async Task<ArchivoPreparado> PrepararAsync(ArchivoDocumental archivo, CancellationToken ct)
    {
        if (archivo.Nombre is not { Length: > 0 and <= 255 } nombre
            || nombre.Any(c => char.IsControl(c) || "/\\:".Contains(c, StringComparison.Ordinal))
            || nombre.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || archivo.Contenido is not { Length: > 0 } bytes || bytes.Length > maximoBytes
            || !ContenidoAdmitido(Path.GetExtension(nombre), bytes))
        {
            throw new CampoCatalogoInvalidoException("Documento", "Seleccione un archivo permitido cuyo formato y tamaño sean válidos.");
        }

        Guid id = archivo.IdCarga is { } carga && carga != Guid.Empty ? carga : Guid.NewGuid();
        string relativa = $"{RutasDocumentales.CarpetaAdministrada}/{id:N}.bin";
        string destino = Resolver(relativa);
        archivos.AsegurarCarpeta(Path.GetDirectoryName(destino)!);
        if (File.Exists(destino))
        {
            throw new ConflictoOperacionException("Esta carga ya se procesó. Consulte el historial antes de repetir la operación.");
        }

        string temporal = destino + $".{Guid.NewGuid():N}.part";
        bool creado = false;
        try
        {
            await using (var flujo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
            {
                creado = true;
                await flujo.WriteAsync(bytes, ct).ConfigureAwait(false);
                await flujo.FlushAsync(ct).ConfigureAwait(false);
                flujo.Flush(flushToDisk: true);
            }

            ct.ThrowIfCancellationRequested();
            try
            {
                File.Move(temporal, destino, overwrite: false);
            }
            catch (IOException) when (File.Exists(destino))
            {
                throw new ConflictoOperacionException("Esta carga ya se procesó. Consulte el historial antes de repetir la operación.");
            }
            return new(nombre, relativa);
        }
        finally
        {
            if (creado)
            {
                Borrar(temporal);
            }
        }
    }

    public async Task<ArchivoDocumental> LeerAsync(string nombre, string ruta, CancellationToken ct)
    {
        string completa = Resolver(ruta);
        if (!archivos.Existe(completa))
        {
            throw new RecursoNoEncontradoException("El archivo no está disponible.");
        }

        await using var flujo = new FileStream(completa, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous);
        if (flujo.Length <= 0 || flujo.Length > maximoBytes)
        {
            throw new CampoCatalogoInvalidoException("Documento", "El archivo excede los límites de descarga.");
        }

        var bytes = new byte[(int)flujo.Length];
        await flujo.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
        if (!ContenidoAdmitido(Path.GetExtension(nombre), bytes))
        {
            throw new CampoCatalogoInvalidoException("Documento", "El formato almacenado no está permitido.");
        }

        return new(nombre, bytes);
    }

    public void Descartar(ArchivoPreparado archivo) => Borrar(Resolver(archivo.Ruta));

    private string Resolver(string ruta)
    {
        if (string.IsNullOrWhiteSpace(rutas.Documentos))
        {
            throw new ConflictoOperacionException("Configure la raíz documental del servidor.");
        }

        return RutaDocumento.Crear(ruta).Resolver(rutas.Documentos);
    }

    private static void Borrar(string archivo)
    {
        try
        {
            File.Delete(archivo);
        }
        catch (IOException)
        {
            // La reconciliación de almacenamiento recoge residuos que el sistema no pudo retirar.
        }
        catch (UnauthorizedAccessException)
        {
            // Se conserva el residuo para reconciliación si cambiaron los permisos.
        }
    }

    internal static bool ContenidoAdmitido(string extension, byte[] bytes)
    {
        ReadOnlySpan<byte> datos = bytes;
        return extension.ToLowerInvariant() switch
        {
            ".pdf" => datos.StartsWith("%PDF-"u8),
            ".png" => datos.StartsWith(FirmaPng),
            ".jpg" or ".jpeg" => datos.StartsWith(FirmaJpeg),
            ".webp" => datos.Length >= 12 && datos.StartsWith("RIFF"u8) && datos[8..].StartsWith("WEBP"u8),
            ".doc" or ".xls" => datos.StartsWith(FirmaOle),
            ".docx" => ContenedorOfficeValido(bytes, "word/document.xml"),
            ".xlsx" => ContenedorOfficeValido(bytes, "xl/workbook.xml"),
            _ => false
        };
    }

    private static bool ContenedorOfficeValido(byte[] datos, string entrada)
    {
        try
        {
            using var buffer = new MemoryStream(datos, writable: false);
            using var archivo = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: false, Encoding.UTF8);
            return archivo.Entries.Count <= 2048 && archivo.GetEntry("[Content_Types].xml") is not null
                && archivo.GetEntry(entrada) is not null
                && !archivo.Entries.Any(item => item.Name.Equals("vbaProject.bin", StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
