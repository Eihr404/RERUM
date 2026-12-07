using Rerum.Application.Operaciones;

namespace Rerum.Infrastructure.Archivos;

public sealed class ComprobadorArchivosSistema : IComprobadorArchivos
{
    public bool Existe(string ruta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruta);
        return File.Exists(ruta);
    }

    public long Tamano(string ruta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruta);
        return File.Exists(ruta) ? new FileInfo(ruta).Length : 0;
    }

    public long? EspacioLibre(string carpeta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(carpeta);

        try
        {
            string? raiz = Path.GetPathRoot(Path.GetFullPath(carpeta));
            if (string.IsNullOrEmpty(raiz) || raiz.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return null;
            }

            DriveInfo unidad = new(raiz);
            return unidad.IsReady ? unidad.AvailableFreeSpace : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void AsegurarCarpeta(string carpeta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(carpeta);
        Directory.CreateDirectory(carpeta);
    }
}
