using Rerum.Application.Configuration;

namespace Rerum.Server.Configuration;

public sealed record RutasAlmacenamiento(string Imagenes, string Documentos, string Respaldos)
{
    public static RutasAlmacenamiento DesdeConfiguracion(IConfiguration configuracion, string raizContenido)
    {
        var archivos = configuracion.GetSection(ArchivosOptions.SectionName).Get<ArchivosOptions>()
            ?? new ArchivosOptions();
        var respaldos = configuracion.GetSection(RespaldosOptions.SectionName).Get<RespaldosOptions>()
            ?? new RespaldosOptions();

        return new RutasAlmacenamiento(
            Resolver(archivos.Imagenes, raizContenido),
            Resolver(archivos.Documentos, raizContenido),
            Resolver(respaldos.Carpeta, raizContenido));
    }

    private static string Resolver(string ruta, string raizContenido)
    {
        if (string.IsNullOrWhiteSpace(ruta))
        {
            return raizContenido;
        }

        return Path.IsPathRooted(ruta) || ruta.StartsWith(@"\\", StringComparison.Ordinal)
            ? Path.GetFullPath(ruta)
            : Path.GetFullPath(Path.Combine(raizContenido, ruta));
    }
}
