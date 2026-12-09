using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Rerum.Contracts.Indicadores;

namespace Rerum.Desktop.Views;

public sealed class GraficoDonaActivos : FrameworkElement
{
    public static readonly DependencyProperty TemaOscuroProperty = DependencyProperty.Register(nameof(TemaOscuro), typeof(bool),
        typeof(GraficoDonaActivos), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty DisponiblesProperty = DependencyProperty.Register(nameof(Disponibles), typeof(int),
        typeof(GraficoDonaActivos), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PrestadosProperty = DependencyProperty.Register(nameof(Prestados), typeof(int),
        typeof(GraficoDonaActivos), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty NoDisponiblesProperty = DependencyProperty.Register(nameof(NoDisponibles), typeof(int),
        typeof(GraficoDonaActivos), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public int Disponibles { get => (int)GetValue(DisponiblesProperty); set => SetValue(DisponiblesProperty, value); }
    public int Prestados { get => (int)GetValue(PrestadosProperty); set => SetValue(PrestadosProperty, value); }
    public int NoDisponibles { get => (int)GetValue(NoDisponiblesProperty); set => SetValue(NoDisponiblesProperty, value); }
    public bool TemaOscuro { get => (bool)GetValue(TemaOscuroProperty); set => SetValue(TemaOscuroProperty, value); }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        double grosor = Math.Max(10, Math.Min(ActualWidth, ActualHeight) * 0.17);
        Point centro = new(ActualWidth / 2, ActualHeight / 2);
        double radio = Math.Max(1, (Math.Min(ActualWidth, ActualHeight) - grosor) / 2);
        double total = Disponibles + Prestados + NoDisponibles;
        Brush neutro = Recurso("Borde", Brushes.LightGray);
        if (total <= 0)
        {
            drawingContext.DrawEllipse(null, new Pen(neutro, grosor), centro, radio, radio);
            return;
        }

        double inicio = -90;
        Dibujar(Disponibles, Recurso("Verde", Brushes.SeaGreen));
        Dibujar(Prestados, Recurso("Violeta", Brushes.MediumPurple));
        Dibujar(NoDisponibles, Recurso("AzulClaro", Brushes.SteelBlue));

        void Dibujar(int valor, Brush pincel)
        {
            if (valor <= 0)
            {
                return;
            }

            double barrido = 360 * valor / total;
            if (barrido >= 359.99)
            {
                drawingContext.DrawEllipse(null, new Pen(pincel, grosor), centro, radio, radio);
                inicio += barrido;
                return;
            }

            Point puntoInicio = Punto(inicio);
            Point puntoFin = Punto(inicio + barrido);
            var geometria = new StreamGeometry();
            using (StreamGeometryContext trazo = geometria.Open())
            {
                trazo.BeginFigure(puntoInicio, false, false);
                trazo.ArcTo(puntoFin, new Size(radio, radio), 0, barrido > 180,
                    SweepDirection.Clockwise, true, false);
            }

            geometria.Freeze();
            drawingContext.DrawGeometry(null, new Pen(pincel, grosor) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, geometria);
            inicio += barrido;
        }

        Point Punto(double angulo)
        {
            double radianes = angulo * Math.PI / 180;
            return new(centro.X + radio * Math.Cos(radianes), centro.Y + radio * Math.Sin(radianes));
        }
    }

    private Brush Recurso(string clave, Brush predeterminado)
        => TryFindResource(clave) as Brush ?? predeterminado;
}

public sealed class GraficoActividad : FrameworkElement
{
    public static readonly DependencyProperty TemaOscuroProperty = DependencyProperty.Register(nameof(TemaOscuro), typeof(bool),
        typeof(GraficoActividad), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PuntosProperty = DependencyProperty.Register(nameof(Puntos),
        typeof(IReadOnlyList<PuntoActividadDto>), typeof(GraficoActividad),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, CambiarPuntos));

    public IReadOnlyList<PuntoActividadDto>? Puntos { get => (IReadOnlyList<PuntoActividadDto>?)GetValue(PuntosProperty); set => SetValue(PuntosProperty, value); }
    public bool TemaOscuro { get => (bool)GetValue(TemaOscuroProperty); set => SetValue(TemaOscuroProperty, value); }

    private static void CambiarPuntos(DependencyObject origen, DependencyPropertyChangedEventArgs cambio)
    {
        if (origen is not GraficoActividad grafico)
        {
            return;
        }

        if (cambio.OldValue is INotifyCollectionChanged anterior)
        {
            anterior.CollectionChanged -= grafico.PuntosActualizados;
        }
        if (cambio.NewValue is INotifyCollectionChanged nuevo)
        {
            nuevo.CollectionChanged += grafico.PuntosActualizados;
        }
    }

    private void PuntosActualizados(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        IReadOnlyList<PuntoActividadDto> puntos = Puntos ?? [];
        double baseY = Math.Max(20, ActualHeight - 24);
        double arriba = 18;
        double alto = Math.Max(1, baseY - arriba);
        const double margenEje = 30;
        double anchoGrafico = Math.Max(1, ActualWidth - margenEje);
        int maximo = Math.Max(1, puntos.SelectMany(item => new[] { item.Prestamos, item.Devoluciones }).DefaultIfEmpty().Max());
        int paso = Math.Max(1, (int)Math.Ceiling(maximo / 4d));
        int escala = paso * 4;
        var lapizEje = new Pen(Recurso("Borde", Brushes.LightGray), 1);
        for (int indice = 0; indice <= 4; indice++)
        {
            int valor = escala - (paso * indice);
            double y = arriba + (alto * indice / 4d);
            drawingContext.DrawLine(lapizEje, new(margenEje, y), new(ActualWidth, y));
            var textoEje = new FormattedText(valor.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9,
                Recurso("TextoSecundario", Brushes.Gray), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            drawingContext.DrawText(textoEje, new Point(margenEje - textoEje.Width - 5, y - textoEje.Height / 2));
        }

        double grupo = anchoGrafico / Math.Max(1, puntos.Count);
        double anchoBarra = Math.Max(3, Math.Min(13, grupo * 0.24));
        Brush prestamos = Recurso("Turquesa", Brushes.Teal);
        Brush devoluciones = Recurso("Marino", Brushes.DarkSlateBlue);
        for (int indice = 0; indice < puntos.Count; indice++)
        {
            PuntoActividadDto item = puntos[indice];
            double centro = margenEje + (grupo * (indice + 0.5));
            DibujarBarra(centro - anchoBarra - 1, item.Prestamos, prestamos);
            DibujarBarra(centro + 1, item.Devoluciones, devoluciones);
            string etiqueta = item.Fecha.ToString("dd/MM", CultureInfo.InvariantCulture);
            var texto = new FormattedText(etiqueta, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 9, Recurso("TextoSecundario", Brushes.Gray), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            drawingContext.DrawText(texto, new Point(centro - texto.Width / 2, baseY + 4));

            void DibujarBarra(double x, int cantidad, Brush color)
            {
                if (cantidad <= 0)
                {
                    return;
                }

                double altura = alto * cantidad / escala;
                drawingContext.DrawRoundedRectangle(color, null, new Rect(x, baseY - altura, anchoBarra, altura), 2, 2);
                var textoCantidad = new FormattedText(cantidad.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9,
                    Recurso("Texto", Brushes.Black), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                drawingContext.DrawText(textoCantidad, new Point(x + (anchoBarra - textoCantidad.Width) / 2,
                    Math.Max(0, baseY - altura - textoCantidad.Height)));
            }
        }
    }

    private Brush Recurso(string clave, Brush predeterminado)
        => TryFindResource(clave) as Brush ?? predeterminado;
}
