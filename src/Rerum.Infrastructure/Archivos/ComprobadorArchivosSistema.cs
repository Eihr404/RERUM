using Rerum.Application.Operaciones;

namespace Rerum.Infrastructure.Archivos;

public sealed class ComprobadorArchivosSistema : IComprobadorArchivos
{
    public bool Existe(string ruta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruta);
        return SinPuntosDeReanalisis(ruta) && File.Exists(ruta);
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
        if (!SinPuntosDeReanalisis(carpeta))
        {
            throw new IOException("La carpeta configurada contiene un enlace o un punto de reanálisis.");
        }

        Directory.CreateDirectory(carpeta);
    }

    private static bool SinPuntosDeReanalisis(string ruta)
    {
        for (string? tramo = Path.GetFullPath(ruta); tramo is not null; tramo = Path.GetDirectoryName(tramo))
        {
            try
            {
                if ((File.GetAttributes(tramo) & FileAttributes.ReparsePoint) != 0)
                {
                    return false;
                }
            }
            catch (FileNotFoundException)
            {
            }
            catch (DirectoryNotFoundException)
            {
            }
        }

        return true;
    }
}
