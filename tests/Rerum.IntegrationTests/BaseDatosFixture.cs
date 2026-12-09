using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

public sealed class BaseDatosFixture : IAsyncLifetime
{
    private readonly string _id = Guid.NewGuid().ToString("N");
    private NpgsqlConnectionStringBuilder? _mantenimiento;
    private string Nombre => $"rerum_test_{_id}";
    private string Marca => $"RERUM F.1:{_id}";
    private bool _marcada;
    private DbContextOptions<RerumDbContext> _semillas = null!;

    public DbContextOptions<RerumDbContext> Opciones { get; private set; } = null!;
    public string CadenaConexionPrueba { get; private set; } = "";
    public string CadenaMantenimientoPrueba { get; private set; } = "";
    public ContextoAuditoria ContextoAuditoria { get; } = new();

    internal static bool Habilitado =>
        Environment.GetEnvironmentVariable("RERUM_TEST_AUTORIZAR_TEMPORALES") == "SI";

    public async Task InitializeAsync()
    {
        if (!Habilitado)
        {
            throw new InvalidOperationException("El aprovisionamiento temporal requiere autorización explícita y ambas conexiones de pruebas.");
        }

        string? cadenaMantenimiento = Environment.GetEnvironmentVariable("RERUM_TEST_CONNECTION");
        string? cadenaOperativa = Environment.GetEnvironmentVariable("RERUM_TEST_OPERATIVA");
        if (string.IsNullOrWhiteSpace(cadenaMantenimiento) || string.IsNullOrWhiteSpace(cadenaOperativa))
        {
            throw new InvalidOperationException("Se requieren las dos conexiones autorizadas de PostgreSQL aislado.");
        }

        var mantenimiento = ValidarConexion(cadenaMantenimiento);
        var operativa = ValidarConexion(cadenaOperativa);
        if (!string.Equals(mantenimiento.Host, operativa.Host, StringComparison.OrdinalIgnoreCase)
            || mantenimiento.Port != operativa.Port || mantenimiento.Username == operativa.Username)
        {
            throw new InvalidOperationException("Use el mismo servidor aislado y dos cuentas distintas.");
        }

        _mantenimiento = mantenimiento;
        await using var control = new NpgsqlConnection(mantenimiento.ConnectionString);
        await control.OpenAsync().ConfigureAwait(false);
        await using (var validar = new NpgsqlCommand("""
            SELECT (rolcreatedb OR rolsuper) AND current_database() = 'rerum_test_control'
            FROM pg_roles WHERE rolname = current_user
            """, control))
        {
            if (await validar.ExecuteScalarAsync().ConfigureAwait(false) is not true)
            {
                throw new InvalidOperationException("El mantenedor debe conectarse a la base de control con CREATEDB.");
            }
        }

        try
        {
            await EjecutarAsync(control, $"CREATE DATABASE \"{Nombre}\" TEMPLATE template0 ENCODING 'UTF8'").ConfigureAwait(false);
            await EjecutarAsync(control, $"COMMENT ON DATABASE \"{Nombre}\" IS '{Marca}'").ConfigureAwait(false);
            _marcada = true;
            await EjecutarAsync(control, $"REVOKE CONNECT ON DATABASE \"{Nombre}\" FROM PUBLIC").ConfigureAwait(false);

            var destino = new NpgsqlConnectionStringBuilder(mantenimiento.ConnectionString) { Database = Nombre };
            CadenaMantenimientoPrueba = destino.ConnectionString;
            await using (var aprovisionar = new NpgsqlConnection(destino.ConnectionString))
            {
                await aprovisionar.OpenAsync().ConfigureAwait(false);
                await ExigirMarcaAsync(aprovisionar, exigirDestino: true).ConfigureAwait(false);
                await using (var rol = new NpgsqlCommand("SELECT set_config('rerum.rol_prueba', @rol, false)", aprovisionar))
                {
                    rol.Parameters.AddWithValue("rol", operativa.Username!);
                    await rol.ExecuteScalarAsync().ConfigureAwait(false);
                }

                foreach (string archivo in new[] { "01_schema.sql", "SemillasPruebas.sql", "PrivilegiosPruebas.sql" })
                {
                    string sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, archivo)).ConfigureAwait(false);
                    await EjecutarAsync(aprovisionar, sql).ConfigureAwait(false);
                }
            }

            operativa.Database = Nombre;
            CadenaConexionPrueba = operativa.ConnectionString;
            await using (var validar = new NpgsqlConnection(CadenaConexionPrueba))
            {
                await validar.OpenAsync().ConfigureAwait(false);
                await ExigirMarcaAsync(validar, exigirDestino: true).ConfigureAwait(false);
            }

            _semillas = CrearOpciones(CadenaMantenimientoPrueba);
            Opciones = CrearOpciones(CadenaConexionPrueba);
        }
        catch
        {
            if (_marcada)
            {
                await DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
    }

    public RerumDbContext CrearContexto() => new(Opciones);
    public RerumDbContext CrearContextoSemillas() => new(_semillas);

    private DbContextOptions<RerumDbContext> CrearOpciones(string cadena) =>
        new DbContextOptionsBuilder<RerumDbContext>().UseNpgsql(cadena)
            .AddInterceptors(new InterceptorAuditoria(ContextoAuditoria)).Options;

    public async Task DisposeAsync()
    {
        if (!_marcada || _mantenimiento is null)
        {
            return;
        }

        await using var conexion = new NpgsqlConnection(_mantenimiento.ConnectionString);
        await conexion.OpenAsync().ConfigureAwait(false);
        await ExigirMarcaAsync(conexion, exigirDestino: false).ConfigureAwait(false);
        await EjecutarAsync(conexion, $"DROP DATABASE \"{Nombre}\"").ConfigureAwait(false);
        _marcada = false;
    }

    private async Task ExigirMarcaAsync(NpgsqlConnection conexion, bool exigirDestino)
    {
        if (conexion.Database != (exigirDestino ? Nombre : "rerum_test_control"))
        {
            throw new InvalidOperationException("Destino distinto del esperado para el fixture.");
        }

        await using var comando = new NpgsqlCommand("""
            SELECT shobj_description(oid, 'pg_database')
            FROM pg_database WHERE datname = @nombre
                AND (@esDestino OR datdba = (current_user::regrole)::oid)
            """, conexion);
        comando.Parameters.AddWithValue("nombre", Nombre);
        comando.Parameters.AddWithValue("esDestino", exigirDestino);
        if (!string.Equals(Marca, await comando.ExecuteScalarAsync().ConfigureAwait(false) as string, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("La base no tiene la marca de propiedad de esta ejecución.");
        }
    }

    internal static NpgsqlConnectionStringBuilder ValidarConexion(string cadena)
    {
        var conexion = new NpgsqlConnectionStringBuilder(cadena);
        if (conexion.Database != "rerum_test_control"
            || conexion.Host is not ("localhost" or "127.0.0.1" or "::1")
            || conexion.Port != 5433
            || string.IsNullOrWhiteSpace(conexion.Username)
            || !string.IsNullOrWhiteSpace(conexion.Options))
        {
            throw new InvalidOperationException("Use exclusivamente una instancia local aislada y rerum_test_control como conexión de control.");
        }

        conexion.Pooling = false;
        conexion.IncludeErrorDetail = false;
        return conexion;
    }

    private static async Task EjecutarAsync(NpgsqlConnection conexion, string sql)
    {
#pragma warning disable CA2100 // Archivos SQL versionados o identificadores generados por el fixture.
        await using var comando = new NpgsqlCommand(sql, conexion);
#pragma warning restore CA2100
        // La eliminación segura de una base temporal puede esperar a que terminen
        // conexiones concurrentes de la suite; el timeout predeterminado de 30 s
        // convertía esa limpieza en un fallo de clase aunque no fallara ninguna prueba.
        comando.CommandTimeout = 120;
        await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}

public sealed class PruebaPostgresFactAttribute : FactAttribute
{
    public PruebaPostgresFactAttribute()
    {
        if (!BaseDatosFixture.Habilitado)
        {
            Skip = "Requiere autorización y credenciales separadas de PostgreSQL aislado.";
        }
    }
}

public sealed class DestinoPruebasPostgresTests
{
    [Theory]
    [InlineData("rerum")]
    [InlineData("rerum_pruebas_manual")]
    [InlineData("postgres")]
    [InlineData("rerum_test_control")]
    public void RechazaBasesQueNoSonDeControl(string baseDatos)
    {
        var cadena = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Database = baseDatos,
            Username = "sintetico"
        };
        Assert.Throws<InvalidOperationException>(() => BaseDatosFixture.ValidarConexion(cadena.ConnectionString));
    }

    [Fact]
    public void RechazaInstanciasQueNoUsanElPuertoAislado5433()
    {
        var cadena = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = 5432,
            Database = "rerum_test_control",
            Username = "sintetico"
        };
        Assert.Throws<InvalidOperationException>(() => BaseDatosFixture.ValidarConexion(cadena.ConnectionString));
    }
}
