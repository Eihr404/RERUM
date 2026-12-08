namespace Rerum.Application.Operaciones;

public sealed record ArchivoDocumental(string Nombre, byte[] Contenido, Guid? IdCarga = null);

public sealed record ArchivoPreparado(string Nombre, string Ruta);

public static class RutasDocumentales
{
    public const string CarpetaAdministrada = "adjuntos";

    public static bool EsAdministrada(string ruta) => ruta.StartsWith(CarpetaAdministrada + "/", StringComparison.OrdinalIgnoreCase);
}

public interface IAlmacenDocumental
{
    Task<ArchivoPreparado> PrepararAsync(ArchivoDocumental archivo, CancellationToken ct);
    Task<ArchivoDocumental> LeerAsync(string nombre, string ruta, CancellationToken ct);
    void Descartar(ArchivoPreparado archivo);
}
