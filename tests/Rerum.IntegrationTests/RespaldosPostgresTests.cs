using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rerum.Application.Configuration;
using Rerum.Application.Respaldos;
using Rerum.Infrastructure.Respaldos;

namespace Rerum.IntegrationTests;

public sealed class RespaldosPostgresTests : IClassFixture<BaseDatosFixture>
{
    private readonly BaseDatosFixture _fixture;

    public RespaldosPostgresTests(BaseDatosFixture fixture) => _fixture = fixture;

    [RestauracionTemporalFact]
    public async Task GeneraVerificaYRestauraEnUnaBaseTemporalQueLuegoElimina()
    {
        await using var contexto = _fixture.CrearContexto();
        string origen = ((NpgsqlConnection)contexto.Database.GetDbConnection()).ConnectionString;
        string carpeta = Path.Combine(Path.GetTempPath(), $"rerum-respaldo-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(carpeta);
        string archivo = Path.Combine(carpeta, "respaldo-test.dump");
        HerramientasRespaldoPostgres herramientas = new(
            origen,
            new RespaldosOptions
            {
                RutaPgDump = RutaHerramienta("pg_dump"),
                RutaPgRestore = RutaHerramienta("pg_restore")
            },
            _fixture.CadenaMantenimientoPrueba);

        try
        {
            ResultadoHerramienta generado = await herramientas.GenerarAsync(archivo, CancellationToken.None);
            Assert.True(generado.Exitoso, generado.Mensaje);

            ResultadoHerramienta verificado = await herramientas.VerificarAsync(archivo, CancellationToken.None);
            Assert.True(verificado.Exitoso, verificado.Mensaje);

            ResultadoRestauracionPrueba restaurado = await herramientas.RestaurarEnPruebaAsync(
                archivo, CancellationToken.None);

            Assert.True(restaurado.Exitoso, restaurado.Mensaje);
            Assert.StartsWith("rerum_restore_test_", restaurado.BaseDatos, StringComparison.Ordinal);
            Assert.True(restaurado.TablasRestauradas >= 27);

            await AfirmarBaseEliminadaAsync(restaurado.BaseDatos);
        }
        finally
        {
            if (Directory.Exists(carpeta))
            {
                Directory.Delete(carpeta, recursive: true);
            }
        }
    }

    [RestauracionTemporalFact]
    public async Task ArchivoInvalidoNoDejaLaBaseTemporalDeRestauracion()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), $"rerum-respaldo-invalido-{Guid.NewGuid():N}");
        Directory.CreateDirectory(carpeta);
        string archivo = Path.Combine(carpeta, "invalido.dump");
        await File.WriteAllBytesAsync(archivo, [1, 2, 3, 4]);
        HerramientasRespaldoPostgres herramientas = new(
            _fixture.CadenaConexionPrueba,
            new RespaldosOptions { RutaPgRestore = RutaHerramienta("pg_restore") },
            _fixture.CadenaMantenimientoPrueba);

        try
        {
            ResultadoRestauracionPrueba resultado = await herramientas.RestaurarEnPruebaAsync(
                archivo, CancellationToken.None);

            Assert.False(resultado.Exitoso);
            Assert.StartsWith("rerum_restore_test_", resultado.BaseDatos, StringComparison.Ordinal);
            await AfirmarBaseEliminadaAsync(resultado.BaseDatos);
        }
        finally
        {
            if (Directory.Exists(carpeta))
            {
                Directory.Delete(carpeta, recursive: true);
            }
        }
    }

    private async Task AfirmarBaseEliminadaAsync(string nombre)
    {
        NpgsqlConnectionStringBuilder mantenimiento = new(_fixture.CadenaMantenimientoPrueba);
        await using NpgsqlConnection conexion = new(mantenimiento.ConnectionString);
        await conexion.OpenAsync();
        await using NpgsqlCommand consultar = new(
            "SELECT COUNT(*)::int FROM pg_database WHERE datname = @nombre",
            conexion);
        consultar.Parameters.AddWithValue("nombre", nombre);
        Assert.Equal(0, (int)(await consultar.ExecuteScalarAsync() ?? -1));
    }

    private static string RutaHerramienta(string nombre)
    {
        string ejecutable = OperatingSystem.IsWindows() ? $"{nombre}.exe" : nombre;
        string rutaInstalada = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL", "19", "bin", ejecutable);
        return File.Exists(rutaInstalada) ? rutaInstalada : ejecutable;
    }
}

internal sealed class RestauracionTemporalFactAttribute : FactAttribute
{
    public RestauracionTemporalFactAttribute()
    {
        if (!BaseDatosFixture.Habilitado || Environment.GetEnvironmentVariable("RERUM_TEST_AUTORIZAR_RESTAURACION") != "SI")
        {
            Skip = "Requiere autorización separada para restaurar un respaldo sintético en otra base temporal.";
        }
    }
}
