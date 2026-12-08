using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Productos;

internal sealed partial class ProductoWindow : Window
{
    private readonly DetalleProductoDto _detalle;
    private readonly Func<EditarDatosProductoRequest, Task<DetalleProductoDto>>? _guardar;
    private bool _guardando;

    public ProductoWindow(Window propietario, DetalleProductoDto detalle, IReadOnlyList<CategoriaAreaDto> categorias,
        Func<EditarDatosProductoRequest, Task<DetalleProductoDto>>? guardar,
        Func<CancellationToken, Task<ImagenProductoDto>> cargarImagen, CancellationToken ct)
    {
        InitializeComponent();
        Owner = propietario;
        _detalle = detalle;
        _guardar = guardar;
        DataContext = detalle;
        ProductoDto dato = detalle.Producto;
        string inventario = dato.EsActivo ? $"Disponibilidad: {dato.Estado}"
            : string.Create(CultureInfo.CurrentCulture, $"Existencias: {dato.CantidadActual:0.##} · {dato.Estado}");
        if (!dato.EsActivo && detalle.Medidas.Count == 1 && detalle.Tallas.Count == 0)
        {
            inventario += " · " + detalle.Medidas[0].Nombre;
        }
        else if (!dato.EsActivo && detalle.Medidas.Count == 0 && detalle.Tallas.Count == 0)
        {
            inventario += " · Control histórico sin clasificar";
        }

        Resumen.Text = $"{dato.CodigoBarras} · {dato.Tipo} · {dato.CategoriaArea}\n{inventario} · Condición: {dato.EstadoOperativo}";
        Relaciones.Text = string.Join(Environment.NewLine, new[]
        {
            $"Marca: {dato.Marca ?? "—"} · Modelo: {dato.Modelo ?? "—"} · Serie: {dato.Serie ?? "—"}",
            $"Códigos de proveedor: {Mostrar(detalle.CodigosProveedor)}",
            $"Medidas: {Mostrar(detalle.Medidas.Select(item => item.Nombre))}",
            $"Existencias por talla: {Mostrar(detalle.Tallas.Select(item => string.Create(CultureInfo.CurrentCulture, $"{item.Nombre} ({item.Cantidad})")))}",
            $"Fechas (adquisición / fabricación / caducidad): {Mostrar(detalle.Fechas.Select(item =>
                string.Create(CultureInfo.CurrentCulture, $"{item.Adquisicion:d} / {item.Fabricacion:d} / {item.Caducidad:d}")))}"
        });
        Barras.Source = PresentacionCodigoBarras.Crear(dato.CodigoBarras);
        Historico.Visibility = Barras.Source is null ? Visibility.Collapsed : Visibility.Visible;
        Edicion.Visibility = GuardarCambios.Visibility = guardar is null ? Visibility.Collapsed : Visibility.Visible;
        Categoria.ItemsSource = categorias.Select(item => new OpcionCategoria(item.Id, $"{item.NombreArea} · {item.CodigoPrefijo}"));
        Categoria.SelectedValue = dato.IdCategoria;
        Nombre.Text = dato.Nombre;
        Marca.Text = dato.Marca ?? "";
        Modelo.Text = dato.Modelo ?? "";
        Serie.Text = dato.Serie ?? "";
        Minimo.Text = dato.StockMinimo.ToString(CultureInfo.CurrentCulture);
        Entrega.Text = dato.LeadTimeDias?.ToString(CultureInfo.CurrentCulture) ?? "";
        Closing += (_, e) => e.Cancel = _guardando;
        if (dato.Imagen is not null)
        {
            Loaded += async (_, _) => await CargarImagenAsync(cargarImagen, ct);
        }
    }

    private async Task CargarImagenAsync(Func<CancellationToken, Task<ImagenProductoDto>> cargar, CancellationToken ct)
    {
        using var vigencia = CancellationTokenSource.CreateLinkedTokenSource(ct);
        void Cancelar(object? sender, EventArgs e) => vigencia.Cancel();
        Closed += Cancelar;
        try
        {
            var imagen = await cargar(vigencia.Token);
            vigencia.Token.ThrowIfCancellationRequested();
            using var archivo = new MemoryStream(imagen.Contenido);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = archivo;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 320;
            bitmap.EndInit();
            Foto.Source = bitmap;
            Foto.Visibility = Visibility.Visible;
            SinFoto.Visibility = Visibility.Collapsed;
        }
        catch (Exception error) when (error is ApiClienteException or OperationCanceledException
            or IOException or NotSupportedException or FileFormatException or ArgumentException)
        {
            SinFoto.Visibility = Visibility.Visible;
        }
        finally
        {
            Closed -= Cancelar;
        }
    }

    private void CambiarFormato(object sender, RoutedEventArgs e)
        => Barras.Source = PresentacionCodigoBarras.Crear(_detalle.Producto.CodigoBarras, Historico.IsChecked == true);

    private async void Guardar(object sender, RoutedEventArgs e)
    {
        if (_guardar is null || _guardando)
        {
            return;
        }

        Error.Text = "";
        if (Categoria.SelectedValue is not int categoria || string.IsNullOrWhiteSpace(Nombre.Text))
        {
            Error.Text = "Seleccione una categoría e ingrese un nombre.";
            return;
        }

        if (!decimal.TryParse(Minimo.Text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out decimal minimo)
            || minimo < 0 || minimo > 99999999.99m || decimal.Round(minimo, 2) != minimo)
        {
            Error.Text = "Ingrese un stock mínimo no negativo con hasta dos decimales.";
            return;
        }

        int? entrega = null;
        if (!string.IsNullOrWhiteSpace(Entrega.Text))
        {
            if (!int.TryParse(Entrega.Text.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out int dias))
            {
                Error.Text = "Ingrese el tiempo de entrega como número entero de días.";
                return;
            }

            entrega = dias;
        }

        _guardando = true;
        Formulario.IsEnabled = false;
        bool guardado = false;
        try
        {
            await _guardar(new(categoria, Nombre.Text, Marca.Text, Modelo.Text, Serie.Text, minimo, entrega));
            guardado = true;
        }
        catch (ApiClienteException error)
        {
            Error.Text = error.Message;
        }
        catch (OperationCanceledException)
        {
            Error.Text = "La operación se canceló. Consulte el producto antes de volver a guardar.";
        }
        finally
        {
            _guardando = false;
            Formulario.IsEnabled = true;
        }

        if (guardado)
        {
            DialogResult = true;
        }
    }

    private static string Mostrar(IEnumerable<string> datos)
    {
        string texto = string.Join(", ", datos);
        return texto.Length == 0 ? "—" : texto;
    }

    private sealed record OpcionCategoria(int Id, string Texto);
}
