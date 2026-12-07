using System.Windows;
using System.Windows.Controls;

namespace Rerum.Desktop.Views;

/// <summary>Distribuye elementos en columnas de igual ancho según el espacio disponible.</summary>
public sealed class PanelAdaptable : Panel
{
    public static readonly DependencyProperty AnchoMinimoProperty = DependencyProperty.Register(
        nameof(AnchoMinimo), typeof(double), typeof(PanelAdaptable),
        new FrameworkPropertyMetadata(144d, FrameworkPropertyMetadataOptions.AffectsMeasure),
        valor => valor is double ancho && double.IsFinite(ancho) && ancho > 0);

    public double AnchoMinimo
    {
        get => (double)GetValue(AnchoMinimoProperty);
        set => SetValue(AnchoMinimoProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        int columnas = ObtenerColumnas(availableSize.Width);
        double ancho = double.IsFinite(availableSize.Width) ? availableSize.Width : columnas * AnchoMinimo;
        double anchoCelda = ancho / columnas;
        double alto = 0;

        for (int inicio = 0; inicio < InternalChildren.Count; inicio += columnas)
        {
            double altoFila = 0;
            for (int i = inicio; i < Math.Min(inicio + columnas, InternalChildren.Count); i++)
            {
                UIElement hijo = InternalChildren[i];
                hijo.Measure(new Size(anchoCelda, double.PositiveInfinity));
                altoFila = Math.Max(altoFila, hijo.DesiredSize.Height);
            }

            alto += altoFila;
        }

        return new Size(ancho, alto);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int columnas = ObtenerColumnas(finalSize.Width);
        double anchoCelda = finalSize.Width / columnas;
        double y = 0;

        for (int inicio = 0; inicio < InternalChildren.Count; inicio += columnas)
        {
            int fin = Math.Min(inicio + columnas, InternalChildren.Count);
            double altoFila = 0;
            for (int i = inicio; i < fin; i++)
            {
                altoFila = Math.Max(altoFila, InternalChildren[i].DesiredSize.Height);
            }

            for (int i = inicio; i < fin; i++)
            {
                InternalChildren[i].Arrange(new Rect((i - inicio) * anchoCelda, y, anchoCelda, altoFila));
            }

            y += altoFila;
        }

        return finalSize;
    }

    private int ObtenerColumnas(double ancho)
    {
        int maximo = Math.Max(1, InternalChildren.Count);
        return double.IsFinite(ancho) ? (int)Math.Clamp(ancho / AnchoMinimo, 1, maximo) : maximo;
    }
}
