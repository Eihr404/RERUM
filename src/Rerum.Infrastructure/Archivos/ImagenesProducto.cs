using Rerum.Domain.Comun;
using Rerum.Domain.ValueObjects;

namespace Rerum.Infrastructure.Archivos;

public static class ImagenesProducto
{
    private const int MaximoBytes = 2 * 1024 * 1024;

    public static async Task<byte[]?> LeerAsync(string raiz, string? relativa, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(relativa))
        {
            return null;
        }

        try
        {
            string ruta = RutaDocumento.Crear(relativa).Resolver(raiz);
            string extension = Path.GetExtension(ruta).ToUpperInvariant();
            if (extension is not (".PNG" or ".JPG" or ".JPEG") || !new ComprobadorArchivosSistema().Existe(ruta))
            {
                return null;
            }

            await using var archivo = File.OpenRead(ruta);
            if (archivo.Length is < 8 or > MaximoBytes)
            {
                return null;
            }

            byte[] contenido = new byte[(int)archivo.Length];
            await archivo.ReadExactlyAsync(contenido, ct).ConfigureAwait(false);
            bool firma = extension == ".PNG"
                ? contenido.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
                : contenido.AsSpan().StartsWith(new byte[] { 255, 216, 255 });
            return firma ? contenido : null;
        }
        catch (Exception error) when (error is ReglaNegocioException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
