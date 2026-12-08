using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rerum.Application.Abstractions;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

/// <summary>
/// Crea una base PostgreSQL temporal por ejecución, aplica la migración y la
/// elimina al terminar. Requiere la variable RERUM_TEST_CONNECTION apuntando a
/// un servidor disponible, por ejemplo:
/// Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres;Password=...
/// </summary>
public sealed class BaseDatosFixture : IAsyncLifetime
{
    private string? _cadenaMantenimiento;
    private string? _nombreBase;

    public DbContextOptions<RerumDbContext> Opciones { get; private set; } = null!;

    public string CadenaConexionPrueba { get; private set; } = string.Empty;

    public ContextoAuditoria ContextoAuditoria { get; } = new();

    public async Task InitializeAsync()
    {
        string? cadena = Environment.GetEnvironmentVariable("RERUM_TEST_CONNECTION");

        if (string.IsNullOrWhiteSpace(cadena))
        {
            throw new InvalidOperationException(
                "Defina RERUM_TEST_CONNECTION para ejecutar las pruebas de persistencia.");
        }

        NpgsqlConnectionStringBuilder mantenimiento = new(cadena);
        mantenimiento.Database = string.IsNullOrWhiteSpace(mantenimiento.Database)
            ? "postgres"
            : mantenimiento.Database;
        _cadenaMantenimiento = mantenimiento.ConnectionString;

        _nombreBase = $"rerum_test_{Guid.NewGuid():N}";

        NpgsqlConnectionStringBuilder prueba = new(cadena)
        {
            Database = _nombreBase
        };
        CadenaConexionPrueba = prueba.ConnectionString;

        await EjecutarSqlAsync(
            _cadenaMantenimiento,
            $"CREATE DATABASE \"{_nombreBase}\" ENCODING 'UTF8' TEMPLATE template0")
            .ConfigureAwait(false);

        Opciones = new DbContextOptionsBuilder<RerumDbContext>()
            .UseNpgsql(prueba.ConnectionString)
            .AddInterceptors(new InterceptorAuditoria(ContextoAuditoria))
            .Options;

        await using RerumDbContext contexto = CrearContexto();
        await contexto.Database.MigrateAsync().ConfigureAwait(false);

        // El esquema no incluye datos iniciales. Los estados de préstamo son
        // catálogo y la aplicación los espera desde la instalación.
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO estado_prestamo (es_pres_desc) VALUES ('PENDIENTE'), ('FINALIZADO'), ('ATRASADO') ")
            .ConfigureAwait(false);

        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO configuracion (clave, valor, descripcion) " +
            "VALUES ('HORA_LIMITE_PRESTAMO', '17:30', 'Hora límite de devolución')")
            .ConfigureAwait(false);
    }

    public Task DisposeAsync()
    {
        if (_nombreBase is null || _cadenaMantenimiento is null)
        {
            return Task.CompletedTask;
        }

        NpgsqlConnection.ClearAllPools();

        return EjecutarSqlAsync(
            _cadenaMantenimiento,
            $"DROP DATABASE IF EXISTS \"{_nombreBase}\" WITH (FORCE)");
    }

    public RerumDbContext CrearContexto() => new(Opciones);

    private static async Task EjecutarSqlAsync(string cadena, string sql)
    {
        await using NpgsqlConnection conexion = new(cadena);
        await conexion.OpenAsync().ConfigureAwait(false);

        await using NpgsqlCommand comando = new(sql, conexion);
        await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}

/// <summary>Omita las pruebas cuando no se configuró una base de datos temporal.</summary>
public sealed class PruebaPostgresFactAttribute : FactAttribute
{
    public PruebaPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RERUM_TEST_CONNECTION")))
        {
            Skip = "Defina RERUM_TEST_CONNECTION para ejecutar las pruebas de persistencia.";
        }
    }
}
