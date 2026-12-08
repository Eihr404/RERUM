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
            Assert.Equal("No hay una cuenta de mantenimiento configurada para restauraciones temporales.", resultado.Mensaje);
        }
        finally
        {
            File.Delete(archivo);
        }
    }
}
