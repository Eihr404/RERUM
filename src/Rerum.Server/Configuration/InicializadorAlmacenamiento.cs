namespace Rerum.Server.Configuration;

public static partial class InicializadorAlmacenamiento
{
    public static void Preparar(RutasAlmacenamiento rutas, ILogger logger)
    {
        Directory.CreateDirectory(rutas.Imagenes);
        Directory.CreateDirectory(rutas.Respaldos);
        PrepararDocumentos(rutas.Documentos, logger);
    }

    private static void PrepararDocumentos(string ruta, ILogger logger)
    {
        try
        {
            Directory.CreateDirectory(ruta);
        }
        catch (IOException ex)
        {
            Advertir(logger, ruta, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            Advertir(logger, ruta, ex);
        }
        catch (System.Security.SecurityException ex)
        {
            Advertir(logger, ruta, ex);
        }
    }

    [LoggerMessage(
        EventId = 1000,
        Level = LogLevel.Warning,
        Message = "No se pudo preparar la carpeta de documentos {Ruta}. Los documentos se marcaran como no encontrados hasta que este disponible.")]
    private static partial void Advertir(ILogger logger, string ruta, Exception ex);
}
