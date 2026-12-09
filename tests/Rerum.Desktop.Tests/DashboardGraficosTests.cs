using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rerum.Desktop.Views;

namespace Rerum.Desktop.Tests;

public sealed class DashboardGraficosTests
{
    [Fact]
    public Task DonaRepresentaCeroCirculoCompletoYPorcionesSinCategoriasCero()
        => EntornoWpfSta.EjecutarAsync(() =>
        {
            Color vacio = ColorDePixel(Renderizar(0, 0, 0), 90, 50);
            Color completa = ColorDePixel(Renderizar(373, 0, 0), 90, 50);
            Color conCategoriasCero = ColorDePixel(Renderizar(25, 0, 0), 90, 50);
            Assert.NotEqual(vacio, completa);
            Assert.Equal(completa, conCategoriasCero);
            Assert.Equal((byte)0, ColorDePixel(Renderizar(373, 0, 0), 50, 50).A);

            RenderTargetBitmap dos = Renderizar(1, 1, 0);
            Assert.NotEqual(ColorDePixel(dos, 90, 50), ColorDePixel(dos, 10, 50));

            RenderTargetBitmap tres = Renderizar(1, 1, 1);
            Color[] porciones = [ColorDePixel(tres, 85, 30), ColorDePixel(tres, 50, 90), ColorDePixel(tres, 15, 30)];
            Assert.Equal(3, porciones.Distinct().Count());
        });

    private static RenderTargetBitmap Renderizar(int disponibles, int prestados, int noDisponibles)
    {
        var grafico = new GraficoDonaActivos
        {
            Disponibles = disponibles,
            Prestados = prestados,
            NoDisponibles = noDisponibles
        };
        grafico.Measure(new Size(100, 100));
        grafico.Arrange(new Rect(0, 0, 100, 100));
        var resultado = new RenderTargetBitmap(100, 100, 96, 96, PixelFormats.Pbgra32);
        resultado.Render(grafico);
        return resultado;
    }

    private static Color ColorDePixel(BitmapSource imagen, int x, int y)
    {
        byte[] pixel = new byte[4];
        imagen.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
    }
}
