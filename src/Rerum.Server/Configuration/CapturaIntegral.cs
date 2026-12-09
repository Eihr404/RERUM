using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Application.Respaldos;
using Rerum.Domain.Comun;
using Rerum.Domain.ValueObjects;
using Rerum.Infrastructure.Archivos;
using Rerum.Infrastructure.Persistence;
using Rerum.Infrastructure.Respaldos;

namespace Rerum.Server.Configuration;

internal sealed class CapturaIntegral(
    RerumDbContext contexto, RutasAlmacenamiento rutas, RespaldosOptions opciones,
    HerramientasRespaldoPostgres herramientas, IConfiguration configuracion, TimeProvider reloj) : ICapturaIntegral
{
    private const string ConsultaArchivos = """
        SELECT 'imagenes', imagen FROM public.producto WHERE imagen IS NOT NULL AND btrim(imagen) <> ''
        UNION ALL
        SELECT 'documentos', ruta FROM public.documento
        """;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task GenerarAsync(string destino, CancellationToken cancellationToken)
    {
        ValidarRaices();
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(TimeSpan.FromMinutes(45));
        CancellationToken ct = limite.Token;
        string trabajo = CrearTrabajo();
        try
        {
            var conexion = (NpgsqlConnection)contexto.Database.GetDbConnection();
            await contexto.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
            Dictionary<string, string> archivos;
            InventarioCaptura inventario;
            string versionPg;
            try
            {
                versionPg = conexion.PostgreSqlVersion.ToString();
                archivos = await ReferenciasAsync(conexion, rutas.Imagenes, rutas.Documentos, ct).ConfigureAwait(false);
                inventario = await MedirAsync(conexion, ct).ConfigureAwait(false);
            }
            finally
            {
                await contexto.Database.CloseConnectionAsync().ConfigureAwait(false);
            }

            string dump = Path.Combine(trabajo, "base.dump");
            ResultadoHerramienta generado = await herramientas.GenerarAsync(dump, ct).ConfigureAwait(false);
            if (!generado.Exitoso)
            {
                throw new ConflictoOperacionException(generado.Mensaje, "respaldo_generacion");
            }

            ResultadoHerramienta catalogo = await herramientas.VerificarAsync(dump, ct).ConfigureAwait(false);
            if (!catalogo.Exitoso)
            {
                throw new ConflictoOperacionException(catalogo.Mensaje, "respaldo_verificacion");
            }

            string config = Path.Combine(trabajo, "recuperacion.json");
            await using (var archivo = new FileStream(config, FileMode.CreateNew, FileAccess.Write))
            {
                var recuperacion = PrepararConfiguracion(configuracion, opciones, inventario);
                await JsonSerializer.SerializeAsync(archivo, recuperacion, Json, ct).ConfigureAwait(false);
            }

            archivos.Add(PaqueteRespaldo.Volcado, dump);
            archivos.Add(PaqueteRespaldo.Configuracion, config);
            string version = typeof(CapturaIntegral).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion ?? typeof(CapturaIntegral).Assembly.GetName().Version!.ToString();
            await PaqueteRespaldo.CrearAsync(destino, archivos, version, versionPg, reloj.GetUtcNow(), ct).ConfigureAwait(false);
            await using var paquete = File.OpenRead(destino);
            await PaqueteRespaldo.VerificarAsync(paquete, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ConflictoOperacionException("La captura agotó su plazo.", "respaldo_generacion");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ReglaNegocioException)
        {
            throw new ConflictoOperacionException("No se pudo generar un paquete íntegro. Revise espacio, rutas y archivos referenciados.",
                "respaldo_generacion");
        }
        finally
        {
            Directory.Delete(trabajo, recursive: true);
        }
    }

    public async Task<ResultadoHerramienta> VerificarAsync(string ruta, CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromMinutes(45));
        try
        {
            await using var paquete = File.OpenRead(ruta);
            await PaqueteRespaldo.VerificarAsync(paquete, limite.Token).ConfigureAwait(false);
            return new(true, "Las rutas, tamaños y huellas coinciden con el manifiesto. No acredita una restauración.");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ReglaNegocioException or JsonException)
        {
            return new(false, "El archivo falta, no se puede leer o no coincide con el manifiesto.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(false, "La comprobación de integridad agotó su plazo.");
        }
    }

    public Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(string ruta, CancellationToken cancellationToken)
        => RestaurarEnPruebaAsync(ruta, null, cancellationToken);

    internal async Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(string ruta,
        Func<NpgsqlConnection, IReadOnlyDictionary<string, string>, CancellationToken, Task>? comprobarRecuperacion,
        CancellationToken cancellationToken)
    {
        if (!opciones.HabilitarEnsayoAislado)
        {
            return new(false, "", 0, "El ensayo aislado no está habilitado.");
        }

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(TimeSpan.FromMinutes(45));
        CancellationToken ct = limite.Token;
        string trabajo = CrearTrabajo();
        try
        {
            await using var paquete = File.OpenRead(ruta);
            ManifiestoRespaldo manifiesto = await PaqueteRespaldo.VerificarAsync(paquete, ct).ConfigureAwait(false);
            paquete.Position = 0;
            using var zip = new ZipArchive(paquete, ZipArchiveMode.Read, leaveOpen: true);
            foreach (ArchivoRespaldo archivo in manifiesto.Archivos)
            {
                string destino = RutaDocumento.Crear(archivo.Ruta).Resolver(trabajo);
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                await using Stream origen = zip.GetEntry(archivo.Ruta)!.Open();
                await using var salida = new FileStream(destino, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await origen.CopyToAsync(salida, ct).ConfigureAwait(false);
            }

            await using var config = File.OpenRead(RutaDocumento.Crear(PaqueteRespaldo.Configuracion).Resolver(trabajo));
            ConfiguracionRecuperable esperada = await JsonSerializer.DeserializeAsync<ConfiguracionRecuperable>(config, Json, ct)
                .ConfigureAwait(false) ?? throw new InvalidDataException("Falta la configuración recuperable.");
            _ = ZonaHorariaRerum.Desde(esperada.ZonaHoraria);
            var esperados = manifiesto.Archivos.Select(archivo => archivo.Ruta)
                .Where(rutaArchivo => rutaArchivo != PaqueteRespaldo.Volcado && rutaArchivo != PaqueteRespaldo.Configuracion)
                .ToHashSet(StringComparer.Ordinal);
            return await herramientas.RestaurarEnPruebaAsync(RutaDocumento.Crear(PaqueteRespaldo.Volcado).Resolver(trabajo),
                async (conexion, token) =>
                {
                    Dictionary<string, string> recuperados = await ReferenciasAsync(conexion, Path.Combine(trabajo, "imagenes"),
                        Path.Combine(trabajo, "documentos"), token).ConfigureAwait(false);
                    if (!esperados.SetEquals(recuperados.Keys)
                        || recuperados.Values.Any(archivo => !new ComprobadorArchivosSistema().Existe(archivo))
                        || esperada.Inventario != await MedirAsync(conexion, token).ConfigureAwait(false))
                    {
                        throw new InvalidDataException("Los datos recuperados no corresponden al paquete.");
                    }

                    if (comprobarRecuperacion is not null)
                    {
                        await comprobarRecuperacion(conexion, recuperados, token).ConfigureAwait(false);
                    }
                }, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ReglaNegocioException or JsonException)
        {
            return new(false, "", 0, "El paquete no reúne las condiciones para un ensayo de recuperación.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(false, "", 0, "La preparación del ensayo aislado agotó su plazo.");
        }
        finally
        {
            Directory.Delete(trabajo, recursive: true);
        }
    }

    private static async Task<Dictionary<string, string>> ReferenciasAsync(
        NpgsqlConnection conexion, string imagenes, string documentos, CancellationToken ct)
    {
        await using var consulta = new NpgsqlCommand(ConsultaArchivos, conexion);
        await using NpgsqlDataReader filas = await consulta.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var archivos = new Dictionary<string, string>(StringComparer.Ordinal);
        while (await filas.ReadAsync(ct).ConfigureAwait(false))
        {
            string componente = filas.GetString(0);
            string raiz = componente == "imagenes" ? imagenes : documentos;
            RutaDocumento relativa = RutaDocumento.Crear(filas.GetString(1));
            archivos.TryAdd($"{componente}/{relativa.Valor}", relativa.Resolver(raiz));
        }

        return archivos;
    }

    private static async Task<InventarioCaptura> MedirAsync(NpgsqlConnection conexion, CancellationToken ct)
    {
        await using var consulta = new NpgsqlCommand("""
            SELECT (SELECT COUNT(*) FROM public.producto),
                   (SELECT COALESCE(SUM(cantidad_actual),0) FROM public.producto),
                   (SELECT COUNT(*) FROM public.administracion),
                   (SELECT COUNT(*) FROM public.compra),
                   (SELECT COUNT(*) FROM public.movimiento),
                   (SELECT COUNT(*) FROM public.prestamo),
                   (SELECT COUNT(*) FROM public.documento),
                   (SELECT COUNT(*) FROM pg_constraint WHERE connamespace = 'public'::regnamespace
                       AND contype = 'f' AND convalidated)
            """, conexion);
        await using NpgsqlDataReader fila = await consulta.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await fila.ReadAsync(ct).ConfigureAwait(false))
        {
            throw new InvalidDataException("No se pudo leer la evidencia de captura.");
        }

        return new(fila.GetInt64(0), fila.GetDecimal(1), fila.GetInt64(2), fila.GetInt64(3), fila.GetInt64(4),
            fila.GetInt64(5), fila.GetInt64(6), fila.GetInt64(7));
    }

    private void ValidarRaices()
    {
        string[] carpetas = [rutas.Imagenes, rutas.Documentos, rutas.Respaldos];
        if (!opciones.RaicesLocalesExclusivas || carpetas.Any(ruta => !EsLocalSegura(ruta)))
        {
            throw new ConflictoOperacionException(
                "La captura integral requiere raíces locales exclusivas sin enlaces. Las raíces compartidas quedan fuera.",
                "respaldo_raices_no_exclusivas");
        }

        if (SeSolapan(rutas.Respaldos, rutas.Imagenes) || SeSolapan(rutas.Respaldos, rutas.Documentos))
        {
            throw new ConflictoOperacionException("La carpeta de respaldos debe estar separada de imágenes y documentos.",
                "respaldo_raices_no_exclusivas");
        }
    }

    private static bool SeSolapan(string primera, string segunda)
    {
        string a = Path.TrimEndingDirectorySeparator(Path.GetFullPath(primera)) + Path.DirectorySeparatorChar;
        string b = Path.TrimEndingDirectorySeparator(Path.GetFullPath(segunda)) + Path.DirectorySeparatorChar;
        return a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
    }

    private string CrearTrabajo()
    {
        if (!EsLocalSegura(rutas.Respaldos))
        {
            throw new ConflictoOperacionException("La carpeta de respaldos debe ser local y sin enlaces.");
        }

        string carpeta = Path.Combine(rutas.Respaldos, $".trabajo-{Guid.NewGuid():N}");
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    private static bool EsLocalSegura(string ruta)
    {
        if (!Directory.Exists(ruta) || ruta.StartsWith(@"\\", StringComparison.Ordinal)
            || ruta.StartsWith("//", StringComparison.Ordinal)
            || (OperatingSystem.IsWindows() && new DriveInfo(Path.GetPathRoot(ruta)!).DriveType != DriveType.Fixed))
        {
            return false;
        }

        for (DirectoryInfo? dir = new(ruta); dir is not null; dir = dir.Parent)
        {
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return false;
            }
        }

        return true;
    }

    internal static ConfiguracionRecuperable PrepararConfiguracion(
        IConfiguration origen, RespaldosOptions opciones, InventarioCaptura inventario)
        => new(ZonaHorariaRerum.ZonaPorDefecto, origen.GetValue("BajaFisica:Horas", 48),
            origen.GetValue("Archivos:MaximoDocumentoBytes", 5 * 1024 * 1024),
            TimeOnly.ParseExact(opciones.HoraProgramada, "HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            opciones.RetencionDias, inventario);

    internal sealed record InventarioCaptura(long Productos, decimal Stock, long Usuarios, long Compras,
        long Movimientos, long Prestamos, long Documentos, long Relaciones);

    internal sealed record ConfiguracionRecuperable(string ZonaHoraria, int BajaHoras, int MaximoDocumentoBytes,
        TimeOnly HoraProgramada, int RetencionDias, InventarioCaptura Inventario);
}
