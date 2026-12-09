using Rerum.Application.Configuration;
using Rerum.Infrastructure.Respaldos;

namespace Rerum.IntegrationTests;

public sealed class HerramientasRespaldoPostgresTests
{
    [Fact]
    public async Task RestauracionTemporalNoReutilizaLaConexionNormalSiFaltaLaCuentaDeMantenimiento()
    {
        string archivo = Path.GetTempFileName();
        try
        {
            HerramientasRespaldoPostgres herramientas = new(
                "Host=localhost;Database=Rerum;Username=rerum_app",
                new RespaldosOptions(),
                cadenaMantenimiento: null);

            var resultado = await herramientas.RestaurarEnPruebaAsync(archivo, CancellationToken.None);

            Assert.False(resultado.Exitoso);
            Assert.Equal("El ensayo requiere habilitación y el destino aislado autorizado.", resultado.Mensaje);
        }
        finally
        {
            File.Delete(archivo);
        }
    }

    [Theory]
    [InlineData("localhost", 5433, "rerum_test_control", "rerum_test_mantenedor")]
    [InlineData("127.0.0.1", 5432, "rerum_test_control", "rerum_test_mantenedor")]
    [InlineData("127.0.0.1", 5433, "postgres", "rerum_test_mantenedor")]
    [InlineData("127.0.0.1", 5433, "rerum_test_control", "rerum_test_operador")]
    public async Task RechazaDestinosNoAutorizadosAntesDeAbrirConexion(string host, int puerto, string baseDatos, string usuario)
    {
        var herramienta = new HerramientasRespaldoPostgres("Host=127.0.0.1;Database=sintetica;Username=rerum_test_operador",
            new RespaldosOptions { HabilitarEnsayoAislado = true, IdentidadControlRestauracion = "marca-sintetica" },
            $"Host={host};Port={puerto};Database={baseDatos};Username={usuario}");

        var resultado = await herramienta.RestaurarEnPruebaAsync("no-hay-archivo.dump", CancellationToken.None);

        Assert.False(resultado.Exitoso);
        Assert.Empty(resultado.BaseDatos);
        Assert.Contains("destino aislado", resultado.Mensaje, StringComparison.Ordinal);
    }
}
