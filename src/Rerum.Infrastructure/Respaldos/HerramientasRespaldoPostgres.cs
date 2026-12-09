using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Npgsql;
using Rerum.Application.Configuration;
using Rerum.Application.Respaldos;

namespace Rerum.Infrastructure.Respaldos;

public sealed class HerramientasRespaldoPostgres : IHerramientasRespaldo
{
    private static readonly TimeSpan TiempoMaximo = TimeSpan.FromMinutes(30);

    private readonly string? _cadenaConexion;
    private readonly string? _cadenaMantenimiento;
    private readonly RespaldosOptions _opciones;

    public HerramientasRespaldoPostgres(
        string? cadenaConexion,
        RespaldosOptions opciones,
        string? cadenaMantenimiento = null)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _cadenaConexion = cadenaConexion;
        _cadenaMantenimiento = cadenaMantenimiento;
        _opciones = opciones;
    }

    public async Task<ResultadoHerramienta> GenerarAsync(string rutaArchivo, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        if (Conexion() is not { } conexion)
        {
            return SinConexion();
        }

        await using (var origen = new NpgsqlConnection(conexion.ConnectionString))
        {
            await origen.OpenAsync(cancellationToken).ConfigureAwait(false);
            if (origen.PostgreSqlVersion.Major != 17)
            {
                return new ResultadoHerramienta(false, "El servidor de origen debe usar PostgreSQL 17.");
            }

            await using var permisos = new NpgsqlCommand("""
                SELECT c.relname, c.relkind::text
                  FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                 WHERE n.nspname = 'public' AND (
                   (c.relkind IN ('r','p','m') AND NOT has_table_privilege(c.oid, 'SELECT'))
                   OR (c.relkind = 'S' AND NOT has_sequence_privilege(c.oid, 'SELECT')))
                 ORDER BY c.relname
                """, origen);
            await using NpgsqlDataReader faltantes = await permisos.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            var objetos = new List<string>();
            while (await faltantes.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                string nombre = faltantes.GetString(0);
                if (Regex.IsMatch(nombre, @"\A[a-z_][a-z0-9_]{0,62}\z"))
                {
                    objetos.Add($"public.{nombre}");
                }
                else
                {
                    objetos.Add("objeto con identificador no estándar");
                }
            }

            if (objetos.Count > 0)
            {
                return new ResultadoHerramienta(false, $"Falta SELECT en: {string.Join(", ", objetos)}.");
            }
        }

        if (!await VersionCompatibleAsync(_opciones.RutaPgDump, cancellationToken).ConfigureAwait(false))
        {
            return new ResultadoHerramienta(false, "Seleccione pg_dump de PostgreSQL 17.");
        }

        string carpeta = Path.GetDirectoryName(Path.GetFullPath(rutaArchivo))!;
        string temporal = Path.Combine(carpeta, $".respaldo-{Guid.NewGuid():N}.tmp");
        await using (File.Open(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
        }

        try
        {
            List<string> argumentos =
        [
            "--format=custom",
            "--no-owner",
            "--no-privileges",
            "--file",
            temporal
        ];
            argumentos.AddRange(ArgumentosConexion(conexion, conexion.Database));

            Ejecucion ejecucion = await EjecutarAsync(_opciones.RutaPgDump, argumentos, conexion, cancellationToken)
                .ConfigureAwait(false);
            if (ejecucion.Codigo != 0)
            {
                return new ResultadoHerramienta(false, ejecucion.Mensaje);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporal, rutaArchivo, overwrite: false);
            return new ResultadoHerramienta(true, "Respaldo generado.");
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    public async Task<ResultadoHerramienta> VerificarAsync(string rutaArchivo, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        if (!await VersionCompatibleAsync(_opciones.RutaPgRestore, cancellationToken).ConfigureAwait(false))
        {
            return new ResultadoHerramienta(false, "Seleccione pg_restore de PostgreSQL 17.");
        }

        NpgsqlConnectionStringBuilder conexion = new();

        Ejecucion ejecucion = await EjecutarAsync(
                _opciones.RutaPgRestore,
                ["--list", rutaArchivo],
                conexion,
                cancellationToken)
            .ConfigureAwait(false);
        return ejecucion.Codigo == 0
            ? new ResultadoHerramienta(true, "El catálogo del archivo es legible. La restauración no se ha verificado.")
            : new ResultadoHerramienta(false, ejecucion.Mensaje);
    }

    public Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(
        string rutaArchivo, CancellationToken cancellationToken)
        => RestaurarEnPruebaAsync(rutaArchivo, null, cancellationToken);

    public async Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(
        string rutaArchivo, Func<NpgsqlConnection, CancellationToken, Task>? validarContenido, CancellationToken ct)
    {
        if (!_opciones.HabilitarEnsayoAislado || ConexionMantenimiento() is not { } conexion)
        {
            return new(false, "", 0, "El ensayo requiere habilitación y el destino aislado autorizado.");
        }

        if (!File.Exists(rutaArchivo) || !await VersionCompatibleAsync(_opciones.RutaPgRestore, ct).ConfigureAwait(false))
        {
            return new(false, "", 0, "No hay un archivo accesible y pg_restore 17 disponible.");
        }

        string basePrueba = $"rerum_restore_test_{Guid.NewGuid():N}";
        string marca = $"RERUM F.4:{Guid.NewGuid():N}";
        bool creada = false;
        bool residuo = false;
        ResultadoRestauracionPrueba resultado;
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TiempoMaximo);
        try
        {
            await using (NpgsqlConnection control = new(conexion.ConnectionString))
            {
                await control.OpenAsync(limite.Token).ConfigureAwait(false);
                await ValidarControlAsync(control, limite.Token).ConfigureAwait(false);
                await using NpgsqlCommand crear = new(
                    $"""CREATE DATABASE "{basePrueba}" WITH TEMPLATE template0 ENCODING 'UTF8'""", control);
                await crear.ExecuteNonQueryAsync(limite.Token).ConfigureAwait(false);
                creada = true;
                await using NpgsqlCommand marcar = new($"""COMMENT ON DATABASE "{basePrueba}" IS '{marca}'""", control);
                await marcar.ExecuteNonQueryAsync(limite.Token).ConfigureAwait(false);
                await ComprobarBasePropiaAsync(control, basePrueba, marca, limite.Token).ConfigureAwait(false);
            }

            NpgsqlConnectionStringBuilder destino = new(conexion.ConnectionString) { Database = basePrueba };
            List<string> argumentos = ["--no-owner", "--no-privileges", "--exit-on-error", "--single-transaction"];
            argumentos.AddRange(ArgumentosConexion(destino, basePrueba));
            argumentos.Add(rutaArchivo);
            Ejecucion ejecucion = await EjecutarAsync(_opciones.RutaPgRestore, argumentos, destino, limite.Token)
                .ConfigureAwait(false);
            if (ejecucion.Codigo != 0)
            {
                resultado = new(false, basePrueba, 0, "pg_restore no completó el ensayo.");
            }
            else
            {
                await using NpgsqlConnection restaurada = new(destino.ConnectionString);
                await restaurada.OpenAsync(limite.Token).ConfigureAwait(false);
                int tablas = await ValidarRecuperacionAsync(restaurada, limite.Token).ConfigureAwait(false);
                if (validarContenido is not null)
                {
                    await validarContenido(restaurada, limite.Token).ConfigureAwait(false);
                }

                resultado = new(true, basePrueba, tablas, "Ensayo aislado completado.");
            }
        }
        catch (Exception ex) when (ex is NpgsqlException or IOException or InvalidDataException or InvalidOperationException
            or Win32Exception or OperationCanceledException or TimeoutException)
        {
            resultado = new(false, basePrueba, 0, "El ensayo no completó la verificación de destino, esquema o contenido.");
        }
        finally
        {
            if (creada)
            {
                try
                {
                    using var limpieza = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                    await using NpgsqlConnection control = new(conexion.ConnectionString);
                    await control.OpenAsync(limpieza.Token).ConfigureAwait(false);
                    await ValidarControlAsync(control, limpieza.Token).ConfigureAwait(false);
                    await ComprobarBasePropiaAsync(control, basePrueba, marca, limpieza.Token).ConfigureAwait(false);
                    await using NpgsqlCommand eliminar = new($"""DROP DATABASE "{basePrueba}" """, control);
                    await eliminar.ExecuteNonQueryAsync(limpieza.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException
                    or OperationCanceledException or TimeoutException)
                {
                    residuo = true;
                }
            }
        }

        return residuo
            ? new(false, basePrueba, resultado.TablasRestauradas, "La limpieza segura se detuvo. Revise la base temporal indicada.")
            : resultado;
    }

    private async Task ValidarControlAsync(NpgsqlConnection control, CancellationToken ct)
    {
        await using var consulta = new NpgsqlCommand("""
            SELECT COALESCE(inet_server_addr() = '127.0.0.1'::inet AND inet_server_port() = 5433
               AND current_database() = 'rerum_test_control' AND current_user = 'rerum_test_mantenedor'
               AND (SELECT rolcreatedb AND NOT rolsuper FROM pg_roles WHERE rolname = current_user)
               AND shobj_description(oid, 'pg_database') = @marca, false)
              FROM pg_database WHERE datname = current_database()
            """, control);
        consulta.Parameters.AddWithValue("marca", _opciones.IdentidadControlRestauracion);
        if (control.PostgreSqlVersion.Major != 17 || await consulta.ExecuteScalarAsync(ct).ConfigureAwait(false) is not true)
        {
            throw new InvalidOperationException("La identidad del destino aislado no coincide.");
        }
    }

    private static async Task ComprobarBasePropiaAsync(NpgsqlConnection control, string nombre, string marca, CancellationToken ct)
    {
        await using var consulta = new NpgsqlCommand("""
            SELECT pg_get_userbyid(datdba) = current_user
               AND shobj_description(oid, 'pg_database') = @marca
               AND NOT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = @nombre)
              FROM pg_database WHERE datname = @nombre
            """, control);
        consulta.Parameters.AddWithValue("nombre", nombre);
        consulta.Parameters.AddWithValue("marca", marca);
        if (await consulta.ExecuteScalarAsync(ct).ConfigureAwait(false) is not true)
        {
            throw new InvalidOperationException("El destino temporal tiene conexiones o no pertenece a la ejecución.");
        }
    }

    private static async Task<int> ValidarRecuperacionAsync(NpgsqlConnection destino, CancellationToken ct)
    {
        await using var consulta = new NpgsqlCommand("""
            SELECT (SELECT count(*)::int FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'),
                   NOT EXISTS (SELECT 1 FROM public.producto WHERE cantidad_actual < 0)
                   AND NOT EXISTS (SELECT 1 FROM public.documento WHERE (id_movimiento IS NULL) = (id_prestamo IS NULL))
                   AND (SELECT count(*) FROM public.administracion) >= 0
                   AND (SELECT count(*) FROM public.compra) >= 0
                   AND (SELECT count(*) FROM public.movimiento) >= 0
                   AND (SELECT count(*) FROM public.prestamo) >= 0
            """, destino);
        await using var fila = await consulta.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await fila.ReadAsync(ct).ConfigureAwait(false) || !fila.GetBoolean(1))
        {
            throw new InvalidOperationException("Los invariantes de recuperación no coinciden.");
        }

        return fila.GetInt32(0);
    }

    public Task<ResultadoHerramienta> RestaurarSobreVigenteAsync(string rutaArchivo,
        IReadOnlyList<RegistroRespaldo> registrosAConservar, CancellationToken cancellationToken)
        => Task.FromResult(new ResultadoHerramienta(false, "La API no puede restaurar la base vigente."));


    private NpgsqlConnectionStringBuilder? Conexion()
    {
        if (string.IsNullOrWhiteSpace(_cadenaConexion))
        {
            return null;
        }

        NpgsqlConnectionStringBuilder conexion = new(_cadenaConexion);
        return string.IsNullOrWhiteSpace(conexion.Database)
            || conexion.Database.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-'))
            || string.IsNullOrWhiteSpace(conexion.Host) || string.IsNullOrWhiteSpace(conexion.Username)
            ? null : conexion;
    }

    private NpgsqlConnectionStringBuilder? ConexionMantenimiento()
    {
        if (string.IsNullOrWhiteSpace(_cadenaMantenimiento) || string.IsNullOrWhiteSpace(_opciones.IdentidadControlRestauracion))
        {
            return null;
        }

        try
        {
            var control = new NpgsqlConnectionStringBuilder(_cadenaMantenimiento) { Pooling = false };
            return control.Host == "127.0.0.1" && control.Port == 5433 && control.Database == "rerum_test_control"
                && control.Username == "rerum_test_mantenedor" && Conexion() is { } operativa
                && operativa.Username != control.Username ? control : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static ResultadoHerramienta SinConexion()
        => new(false, "No hay una cadena de conexión ConnectionStrings:Rerum configurada en el servidor.");

    private static async Task<bool> VersionCompatibleAsync(string programa, CancellationToken ct)
    {
        Ejecucion version = await EjecutarAsync(programa, ["--version"], new(), ct, leerVersion: true).ConfigureAwait(false);
        return version.Codigo == 0 && Regex.IsMatch(version.Mensaje, @"\Apg_(dump|restore) \(PostgreSQL\) 17(?:\.|\s|$)");
    }

    private static IEnumerable<string> ArgumentosConexion(NpgsqlConnectionStringBuilder conexion, string? baseDatos)
    {
        if (!string.IsNullOrWhiteSpace(conexion.Host))
        {
            yield return "--host";
            yield return conexion.Host;
        }

        if (conexion.Port > 0)
        {
            yield return "--port";
            yield return conexion.Port.ToString(CultureInfo.InvariantCulture);
        }

        if (!string.IsNullOrWhiteSpace(conexion.Username))
        {
            yield return "--username";
            yield return conexion.Username;
        }

        yield return "--no-password";

        if (!string.IsNullOrWhiteSpace(baseDatos))
        {
            yield return "--dbname";
            yield return baseDatos;
        }
    }

    private static async Task<Ejecucion> EjecutarAsync(
        string programa,
        IEnumerable<string> argumentos,
        NpgsqlConnectionStringBuilder conexion,
        CancellationToken cancellationToken, bool leerVersion = false)
    {
        ProcessStartInfo inicio = new(programa)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (string argumento in argumentos)
        {
            inicio.ArgumentList.Add(argumento);
        }

        foreach (string clave in inicio.Environment.Keys.Where(clave => clave.StartsWith("PG", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            inicio.Environment.Remove(clave);
        }

        inicio.Environment["PGSSLMODE"] = conexion.SslMode switch
        {
            SslMode.VerifyFull => "verify-full",
            SslMode.VerifyCA => "verify-ca",
            _ => conexion.SslMode.ToString().ToLowerInvariant()
        };
        if (!string.IsNullOrWhiteSpace(conexion.RootCertificate))
        {
            inicio.Environment["PGSSLROOTCERT"] = conexion.RootCertificate;
        }

        if (!string.IsNullOrEmpty(conexion.Password))
        {
            inicio.Environment["PGPASSWORD"] = conexion.Password;
        }

        using Process proceso = new() { StartInfo = inicio };
        try
        {
            if (!proceso.Start())
            {
                return new Ejecucion(-1, $"No se pudo iniciar {Path.GetFileName(programa)}.");
            }
        }
        catch (Win32Exception)
        {
            return new Ejecucion(
                -1,
                $"No se encontró {programa}. Configure Respaldos:RutaPgDump y Respaldos:RutaPgRestore en appsettings.");
        }

        Task<string>? version = leerVersion ? proceso.StandardOutput.ReadToEndAsync() : null;
        Task salida = version ?? proceso.StandardOutput.BaseStream.CopyToAsync(Stream.Null, CancellationToken.None);
        Task errores = proceso.StandardError.BaseStream.CopyToAsync(Stream.Null, CancellationToken.None);

        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(leerVersion ? TimeSpan.FromSeconds(10) : TiempoMaximo);

        try
        {
            await proceso.WaitForExitAsync(limite.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                proceso.Kill(entireProcessTree: true);
                using var cierre = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await proceso.WaitForExitAsync(cierre.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or OperationCanceledException)
            {
            }

            return new Ejecucion(-1, $"{Path.GetFileName(programa)} se canceló o superó el tiempo máximo.");
        }

        await Task.WhenAll(salida, errores).ConfigureAwait(false);
        int codigo = proceso.ExitCode;
        string mensaje = codigo == 0 && version is not null
            ? await version.ConfigureAwait(false)
            : "La herramienta PostgreSQL no completó la operación.";
        return new Ejecucion(codigo, mensaje);
    }


    private sealed record Ejecucion(int Codigo, string Mensaje);
}
