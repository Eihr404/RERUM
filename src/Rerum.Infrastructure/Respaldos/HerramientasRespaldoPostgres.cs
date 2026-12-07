using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Npgsql;
using Rerum.Application.Configuration;
using Rerum.Application.Respaldos;

namespace Rerum.Infrastructure.Respaldos;

public sealed class HerramientasRespaldoPostgres : IHerramientasRespaldo
{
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

    public Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(string rutaArchivo, CancellationToken cancellationToken)
        => Task.FromResult(new ResultadoRestauracionPrueba(false, string.Empty, 0, "La restauración requiere un procedimiento de mantenimiento autorizado."));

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

        Task salida = proceso.StandardOutput.BaseStream.CopyToAsync(Stream.Null, CancellationToken.None);
        Task errores = proceso.StandardError.BaseStream.CopyToAsync(Stream.Null, CancellationToken.None);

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

        await Task.WhenAll(salida, errores).ConfigureAwait(false);
        return new Ejecucion(proceso.ExitCode, "La herramienta PostgreSQL no completó la operación.");
    }


    private sealed record Ejecucion(int Codigo, string Mensaje);
}
