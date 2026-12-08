using System.Windows;
using System.Windows.Media;
using ZXing;
using ZXing.Common;

namespace Rerum.Desktop.Modules.Productos;

internal static class PresentacionCodigoBarras
{
    public static ImageSource? Crear(string codigo, bool historico = false)
    {
        if (string.IsNullOrEmpty(codigo) || codigo.Length > 50 ||
            codigo.Any(c => c is not (>= 'A' and <= 'Z' or >= '0' and <= '9' or '-')))
        {
            return null;
        }

        var barras = new MultiFormatWriter().encode(codigo,
            historico ? BarcodeFormat.CODE_39 : BarcodeFormat.CODE_128, 0, 1);
        var dibujo = new DrawingGroup();
        dibujo.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, barras.Width, 48))));
        for (int columna = 0; columna < barras.Width; columna++)
        {
            if (barras[columna, 0])
            {
                dibujo.Children.Add(new GeometryDrawing(Brushes.Black, null,
                    new RectangleGeometry(new Rect(columna, 0, 1, 48))));
            }
        }

        var imagen = new DrawingImage(dibujo);
        imagen.Freeze();
        return imagen;
    }
}
