using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Rerum.Domain.ValueObjects;

namespace Rerum.Infrastructure.Respaldos;

public sealed record ArchivoRespaldo(string Ruta, long Tamano, string Sha256);

public sealed record ManifiestoRespaldo(
    Guid Id, int Formato, string VersionRerum, DateTimeOffset FechaUtc, string VersionPostgreSql,
    IReadOnlyList<ArchivoRespaldo> Archivos, IReadOnlyList<string> Advertencias);

public static class PaqueteRespaldo
{
    public const string Volcado = "postgres/base.dump";
    public const string Configuracion = "configuracion/recuperacion.json";
    private const string Manifiesto = "manifiesto.json";
    private const int MaxArchivos = 20_000;
    private const long MaxBytes = 64L * 1024 * 1024 * 1024;
    private const int MaxManifiestoBytes = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task CrearAsync(
        string destino, IReadOnlyDictionary<string, string> origenes, string versionRerum,
        string versionPostgreSql, DateTimeOffset fechaUtc, CancellationToken ct)
    {
        ValidarNombres(origenes.Keys);
        var archivos = new List<ArchivoRespaldo>(origenes.Count);
        await using var salida = new FileStream(destino, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(salida, ZipArchiveMode.Create, leaveOpen: true);
        long total = 0;
        foreach ((string ruta, string origen) in origenes.OrderBy(par => par.Key, StringComparer.Ordinal))
        {
            if (!new Archivos.ComprobadorArchivosSistema().Existe(origen))
            {
                throw new InvalidDataException("Falta un archivo referenciado o su ruta es insegura.");
            }

            await using var entrada = new FileStream(origen, FileMode.Open, FileAccess.Read, FileShare.Read);
            total = Sumar(total, entrada.Length);
            byte[] huella = await SHA256.HashDataAsync(entrada, ct).ConfigureAwait(false);
            entrada.Position = 0;
            await using Stream contenido = zip.CreateEntry(ruta, CompressionLevel.NoCompression).Open();
            await entrada.CopyToAsync(contenido, ct).ConfigureAwait(false);
            archivos.Add(new ArchivoRespaldo(ruta, entrada.Length, Convert.ToHexString(huella)));
        }

        await using Stream manifiesto = zip.CreateEntry(Manifiesto).Open();
        await JsonSerializer.SerializeAsync(manifiesto, new ManifiestoRespaldo(Guid.NewGuid(), 1, versionRerum,
            fechaUtc.ToUniversalTime(), versionPostgreSql, archivos,
            ["Los secretos, roles globales y privilegios se reprovisionan por separado."]), Json, ct).ConfigureAwait(false);
    }

    public static async Task<ManifiestoRespaldo> VerificarAsync(Stream flujo, CancellationToken ct)
    {
        using var zip = new ZipArchive(flujo, ZipArchiveMode.Read, leaveOpen: true);
        if (zip.Entries.Count > MaxArchivos + 1)
        {
            throw new InvalidDataException("El paquete supera el límite de archivos.");
        }

        var entradas = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (ZipArchiveEntry entrada in zip.Entries)
        {
            int tipoUnix = (entrada.ExternalAttributes >> 16) & 0xF000;
            if ((entrada.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0
                || tipoUnix is not (0 or 0x8000) || !entradas.TryAdd(entrada.FullName, entrada))
            {
                throw new InvalidDataException("El paquete contiene enlaces o nombres duplicados.");
            }
        }

        if (!entradas.Remove(Manifiesto, out ZipArchiveEntry? registro) || registro.FullName != Manifiesto
            || registro.Length > MaxManifiestoBytes)
        {
            throw new InvalidDataException("Falta un manifiesto válido.");
        }

        await using Stream registroJson = registro.Open();
        byte[] manifiestoBytes = new byte[(int)registro.Length];
        await registroJson.ReadExactlyAsync(manifiestoBytes, ct).ConfigureAwait(false);
        if (registroJson.ReadByte() != -1)
        {
            throw new InvalidDataException("El manifiesto excede su longitud declarada.");
        }

        ManifiestoRespaldo? manifiesto = JsonSerializer.Deserialize<ManifiestoRespaldo>(manifiestoBytes, Json);
        if (manifiesto is not { Formato: 1, Archivos: not null, Advertencias: not null }
            || manifiesto.Id == Guid.Empty || manifiesto.FechaUtc == default || manifiesto.FechaUtc.Offset != TimeSpan.Zero
            || string.IsNullOrWhiteSpace(manifiesto.VersionRerum) || string.IsNullOrWhiteSpace(manifiesto.VersionPostgreSql)
            || manifiesto.Archivos.Any(archivo => archivo is null || string.IsNullOrEmpty(archivo.Ruta))
            || manifiesto.Archivos.Count != entradas.Count)
        {
            throw new InvalidDataException("Versión o contenido de manifiesto inválido.");
        }

        ValidarNombres(manifiesto.Archivos.Select(archivo => archivo.Ruta));
        long total = 0;
        foreach (ArchivoRespaldo archivo in manifiesto.Archivos)
        {
            if (!entradas.TryGetValue(archivo.Ruta, out ZipArchiveEntry? entrada)
                || entrada.FullName != archivo.Ruta || entrada.Length != archivo.Tamano
                || (archivo.Ruta == Configuracion && entrada.Length > 1024 * 1024))
            {
                throw new InvalidDataException("Falta un archivo declarado o su tamaño no coincide.");
            }

            total = Sumar(total, entrada.Length);
            await using Stream contenido = entrada.Open();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[64 * 1024];
            long leidos = 0;
            int cantidad;
            while ((cantidad = await contenido.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                leidos += cantidad;
                if (leidos > entrada.Length)
                {
                    throw new InvalidDataException("El contenido excede su longitud declarada.");
                }

                hash.AppendData(buffer, 0, cantidad);
            }

            if (leidos != archivo.Tamano || Convert.ToHexString(hash.GetHashAndReset()) != archivo.Sha256)
            {
                throw new InvalidDataException("La huella del archivo no coincide.");
            }
        }

        return manifiesto;
    }

    private static long Sumar(long total, long longitud)
        => longitud < 0 || longitud > MaxBytes - total
            ? throw new InvalidDataException("El paquete supera el límite de tamaño.")
            : total + longitud;

    private static void ValidarNombres(IEnumerable<string> rutas)
    {
        var nombres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string ruta in rutas)
        {
            if (nombres.Count >= MaxArchivos || ruta.Length > 1024 || !nombres.Add(ruta)
                || RutaDocumento.Crear(ruta).Valor != ruta || ruta.Any(c => char.IsControl(c) || "<>\"|?*".Contains(c))
                || ruta.Split('/').Any(EsNombreReservado)
                || (ruta != Volcado && ruta != Configuracion
                    && !ruta.StartsWith("imagenes/", StringComparison.Ordinal)
                    && !ruta.StartsWith("documentos/", StringComparison.Ordinal)))
            {
                throw new InvalidDataException("El paquete contiene una ruta inválida o duplicada.");
            }
        }

        if (!nombres.Contains(Volcado) || !nombres.Contains(Configuracion)
            || nombres.Any(ruta => Prefijos(ruta).Any(nombres.Contains)))
        {
            throw new InvalidDataException("Faltan componentes obligatorios o hay colisiones de rutas.");
        }
    }

    private static IEnumerable<string> Prefijos(string ruta)
    {
        for (int i = ruta.IndexOf('/'); i >= 0; i = ruta.IndexOf('/', i + 1))
        {
            yield return ruta[..i];
        }
    }

    private static bool EsNombreReservado(string segmento)
    {
        string baseNombre = segmento.Split('.')[0].ToUpperInvariant();
        return baseNombre is "CON" or "PRN" or "AUX" or "NUL"
            || (baseNombre.Length == 4 && (baseNombre.StartsWith("COM", StringComparison.Ordinal)
                || baseNombre.StartsWith("LPT", StringComparison.Ordinal))
                && "0123456789\u00b9\u00b2\u00b3".Contains(baseNombre[3]));
    }
}
