using Rerum.Domain.Comun;

namespace Rerum.Domain.ValueObjects;

/// <summary>
/// Ruta relativa a la carpeta compartida de documentos. Nunca es una ruta
/// absoluta: la aplicación la resuelve contra la raíz configurada.
/// </summary>
public sealed record RutaDocumento
{
    private RutaDocumento(string valor)
    {
        Valor = valor;
    }

    public string Valor { get; }

    /// <summary>Valida y normaliza una ruta relativa escrita por el usuario.</summary>
    public static RutaDocumento Crear(string ruta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruta);

        string recortada = ruta.Trim().Replace('\\', '/');

        if (Path.IsPathRooted(recortada)
            || recortada.Contains("://", StringComparison.Ordinal))
        {
            throw new ReglaNegocioException("La ruta del documento debe ser relativa a la carpeta compartida.");
        }

        string[] segmentos = recortada
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (segmentos.Length == 0)
        {
            throw new ReglaNegocioException("La ruta del documento no puede estar vacía.");
        }

        char[] caracteresInvalidos = Path.GetInvalidFileNameChars();

        foreach (string segmento in segmentos)
        {
            if (segmento is "." or ".." || segmento.EndsWith('.') || segmento.Contains(':'))
            {
                throw new ReglaNegocioException("La ruta del documento no puede salir de la carpeta compartida.");
            }

            if (segmento.IndexOfAny(caracteresInvalidos) >= 0)
            {
                throw new ReglaNegocioException("La ruta del documento contiene caracteres no válidos.");
            }
        }

        return new RutaDocumento(string.Join('/', segmentos));
    }

    /// <summary>Resuelve la ruta contra la raíz y comprueba que no se salga de ella.</summary>
    public string Resolver(string raiz)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(raiz);

        string raizCompleta = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz));
        string rutaCompleta = Path.GetFullPath(
            Path.Combine(raizCompleta, Valor.Replace('/', Path.DirectorySeparatorChar)));

        string prefijoValido = raizCompleta + Path.DirectorySeparatorChar;

        if (!rutaCompleta.StartsWith(prefijoValido, StringComparison.OrdinalIgnoreCase))
        {
            throw new ReglaNegocioException("La ruta del documento queda fuera de la carpeta compartida.");
        }

        return rutaCompleta;
    }

    public override string ToString() => Valor;
}
