using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Npgsql;
using Rerum.Application.Configuration;
using Rerum.Application.Respaldos;

namespace Rerum.Infrastructure.Respaldos;

public sealed class HerramientasRespaldoPostgres : IHerramientasRespaldo
{
    private const string BasePrueba = "rerum_prueba_restauracion";
    private const string SqlEliminarBasePrueba = "DROP DATABASE IF EXISTS rerum_prueba_restauracion WITH (FORCE)";
    private const string SqlCrearBasePrueba = "CREATE DATABASE rerum_prueba_restauracion";
    private const string SqlContarTablas =
        "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'";
    private const string SqlConservarRespaldo =
        "INSERT INTO respaldo (numero, nombre_archivo, ruta, fecha_hora, tamano_bytes, id_admin, verificado) "
        + "VALUES (@numero, @nombre, @ruta, @fecha, @tamano, "
        + "(SELECT id_admin FROM administracion WHERE id_admin = @idAdmin), @verificado) "
        + "ON CONFLICT DO NOTHING";

    private static readonly TimeSpan TiempoMaximo = TimeSpan.FromMinutes(30);

    private readonly string? _cadenaConexion;
    private readonly RespaldosOptions _opciones;

    public HerramientasRespaldoPostgres(string? cadenaConexion, RespaldosOptions opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _cadenaConexion = cadenaConexion;
        _opciones = opciones;
    }

    public async Task<ResultadoHerramienta> GenerarAsync(string rutaArchivo, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        if (Conexion() is not { } conexion)
        {
            return SinConexion();
        }

        List<string> argumentos =
        [
            "--format=custom",
            "--no-owner",
            "--no-privileges",
            "--file",
            rutaArchivo
        ];
        argumentos.AddRange(ArgumentosConexion(conexion, conexion.Database));

        Ejecucion ejecucion = await EjecutarAsync(_opciones.RutaPgDump, argumentos, conexion, cancellationToken)
            .ConfigureAwait(false);
        return ejecucion.Codigo == 0
            ? new ResultadoHerramienta(true, "Respaldo generado.")
            : new ResultadoHerramienta(false, ejecucion.Mensaje);
    }

    public async Task<ResultadoHerramienta> VerificarAsync(string rutaArchivo, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        NpgsqlConnectionStringBuilder conexion = Conexion() ?? new NpgsqlConnectionStringBuilder();

        Ejecucion ejecucion = await EjecutarAsync(
                _opciones.RutaPgRestore,
                ["--list", rutaArchivo],
                conexion,
                cancellationToken)
            .ConfigureAwait(false);
        return ejecucion.Codigo == 0
            ? new ResultadoHerramienta(true, "El respaldo es legible por pg_restore.")
            : new ResultadoHerramienta(false, ejecucion.Mensaje);
    }

    public async Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(
        string rutaArchivo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        if (Conexion() is not { } conexion)
        {
            return new ResultadoRestauracionPrueba(false, BasePrueba, 0, SinConexion().Mensaje);
        }

        try
        {
            await MantenerBasePruebaAsync(conexion, crear: false, cancellationToken).ConfigureAwait(false);
            await MantenerBasePruebaAsync(conexion, crear: true, cancellationToken).ConfigureAwait(false);

            List<string> argumentos =
            [
                "--no-owner",
                "--no-privileges",
                "--exit-on-error"
            ];
            argumentos.AddRange(ArgumentosConexion(conexion, BasePrueba));
            argumentos.Add(rutaArchivo);

            Ejecucion ejecucion = await EjecutarAsync(_opciones.RutaPgRestore, argumentos, conexion, cancellationToken)
                .ConfigureAwait(false);
            if (ejecucion.Codigo != 0)
            {
                return new ResultadoRestauracionPrueba(false, BasePrueba, 0, ejecucion.Mensaje);
            }

            int tablas = await ContarTablasAsync(conexion, cancellationToken).ConfigureAwait(false);
            return new ResultadoRestauracionPrueba(
                tablas > 0,
                BasePrueba,
                tablas,
                tablas > 0
                    ? $"Restauración de prueba correcta: {tablas.ToString(CultureInfo.InvariantCulture)} tablas."
                    : "La restauración de prueba terminó sin tablas.");
        }
        catch (NpgsqlException ex)
        {
            return new ResultadoRestauracionPrueba(
                false,
                BasePrueba,
                0,
                $"PostgreSQL rechazó la restauración de prueba. Verifique que el rol tenga permiso CREATEDB. {ex.Message}");
        }
        finally
        {
            try
            {
                await MantenerBasePruebaAsync(conexion, crear: false, CancellationToken.None).ConfigureAwait(false);
            }
            catch (NpgsqlException)
            {
            }
        }
    }

    public async Task<ResultadoHerramienta> RestaurarSobreVigenteAsync(
        string rutaArchivo,
        IReadOnlyList<RegistroRespaldo> registrosAConservar,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        ArgumentNullException.ThrowIfNull(registrosAConservar);
        if (Conexion() is not { } conexion)
        {
            return SinConexion();
        }

        List<string> argumentos =
        [
            "--clean",
            "--if-exists",
            "--no-owner",
            "--no-privileges",
            "--single-transaction",
            "--exit-on-error"
        ];
        argumentos.AddRange(ArgumentosConexion(conexion, conexion.Database));
        argumentos.Add(rutaArchivo);

        NpgsqlConnection.ClearAllPools();
        Ejecucion ejecucion = await EjecutarAsync(_opciones.RutaPgRestore, argumentos, conexion, cancellationToken)
            .ConfigureAwait(false);
        if (ejecucion.Codigo != 0)
        {
            return new ResultadoHerramienta(false, ejecucion.Mensaje);
        }

        NpgsqlConnection.ClearAllPools();
        try
        {
            await ConservarRegistrosAsync(conexion, registrosAConservar, cancellationToken).ConfigureAwait(false);
        }
        catch (NpgsqlException ex)
        {
            return new ResultadoHerramienta(
                true,
                $"La base se restauró, pero no se pudieron conservar los registros de respaldo: {ex.Message}");
        }

        return new ResultadoHerramienta(true, "Base restaurada.");
    }

    private NpgsqlConnectionStringBuilder? Conexion()
    {
        if (string.IsNullOrWhiteSpace(_cadenaConexion))
        {
            return null;
        }

        NpgsqlConnectionStringBuilder conexion = new(_cadenaConexion);
        return string.IsNullOrWhiteSpace(conexion.Database) ? null : conexion;
    }

    private static ResultadoHerramienta SinConexion()
        => new(false, "No hay una cadena de conexión ConnectionStrings:Rerum configurada en el servidor.");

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
        CancellationToken cancellationToken)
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

        Task<string> salida = proceso.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> errores = proceso.StandardError.ReadToEndAsync(cancellationToken);

        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(TiempoMaximo);

        try
        {
            await proceso.WaitForExitAsync(limite.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                proceso.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }

            return new Ejecucion(-1, $"{Path.GetFileName(programa)} se canceló o superó el tiempo máximo.");
        }

        await salida.ConfigureAwait(false);
        string textoError = (await errores.ConfigureAwait(false)).Trim();
        if (textoError.Length > 1000)
        {
            textoError = textoError[..1000];
        }

        return new Ejecucion(
            proceso.ExitCode,
            textoError.Length == 0
                ? $"{Path.GetFileName(programa)} terminó con código {proceso.ExitCode.ToString(CultureInfo.InvariantCulture)}."
                : textoError);
    }

    private static async Task MantenerBasePruebaAsync(
        NpgsqlConnectionStringBuilder conexion,
        bool crear,
        CancellationToken cancellationToken)
    {
        NpgsqlConnectionStringBuilder destino = new(conexion.ConnectionString)
        {
            Database = "postgres",
            Pooling = false
        };

        await using NpgsqlConnection conexionBase = new(destino.ConnectionString);
        await conexionBase.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlCommand comando = conexionBase.CreateCommand();
        if (crear)
        {
            comando.CommandText = SqlCrearBasePrueba;
        }
        else
        {
            comando.CommandText = SqlEliminarBasePrueba;
        }

        await comando.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> ContarTablasAsync(
        NpgsqlConnectionStringBuilder conexion,
        CancellationToken cancellationToken)
    {
        NpgsqlConnectionStringBuilder destino = new(conexion.ConnectionString)
        {
            Database = BasePrueba,
            Pooling = false
        };

        await using NpgsqlConnection conexionBase = new(destino.ConnectionString);
        await conexionBase.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlCommand comando = conexionBase.CreateCommand();
        comando.CommandText = SqlContarTablas;
        object? valor = await comando.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(valor, CultureInfo.InvariantCulture);
    }

    private static async Task ConservarRegistrosAsync(
        NpgsqlConnectionStringBuilder conexion,
        IReadOnlyList<RegistroRespaldo> registros,
        CancellationToken cancellationToken)
    {
        NpgsqlConnectionStringBuilder destino = new(conexion.ConnectionString) { Pooling = false };
        await using NpgsqlConnection conexionBase = new(destino.ConnectionString);
        await conexionBase.OpenAsync(cancellationToken).ConfigureAwait(false);

        foreach (RegistroRespaldo registro in registros)
        {
            await using NpgsqlCommand comando = conexionBase.CreateCommand();
            comando.CommandText = SqlConservarRespaldo;
            comando.Parameters.AddWithValue("numero", registro.Numero);
            comando.Parameters.AddWithValue("nombre", registro.NombreArchivo);
            comando.Parameters.AddWithValue("ruta", registro.Ruta);
            comando.Parameters.AddWithValue("fecha", registro.FechaHora.ToUniversalTime());
            comando.Parameters.AddWithValue("tamano", registro.TamanoBytes);
            comando.Parameters.AddWithValue("idAdmin", (object?)registro.IdAdmin ?? DBNull.Value);
            comando.Parameters.AddWithValue("verificado", registro.Verificado);
            await comando.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed record Ejecucion(int Codigo, string Mensaje);
}
