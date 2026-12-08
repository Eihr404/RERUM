using Rerum.Application.Catalogos;
using Rerum.Application.Productos;
using Rerum.Infrastructure.Archivos;

namespace Rerum.IntegrationTests;

public sealed class ProductosSeguridadTests
{
    [Theory]
    [InlineData("../afuera.png")]
    [InlineData("..\\afuera.jpg")]
    [InlineData("C:\\archivo.png")]
    [InlineData("https://servidor/imagen.jpg")]
    [InlineData("imagen.svg")]
    public async Task ImagenDeProductoRechazaRutasOFormatosFueraDelContrato(string relativa)
        => Assert.Null(await ImagenesProducto.LeerAsync(Path.GetTempPath(), relativa, CancellationToken.None));

    [Fact]
    public void CodigoNuevoRespetaFormatoYLosHistoricosSeValidanSinCambios()
    {
        Assert.Equal("SL3-JAR-012", ProductosService.FormarCodigoNuevo("SL3-JAR", "012"));
        Assert.Equal("historico-01", ProductosService.ValidarCodigo("historico-01"));
        Assert.Throws<CampoCatalogoInvalidoException>(() => ProductosService.FormarCodigoNuevo("SL3-JAR", "*12*"));
    }
}
