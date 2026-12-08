using System.Globalization;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Productos;

internal sealed partial class SelectorProductos : UserControl, IDisposable
{
    private CancellationTokenSource? _vigencia;
    private CancellationTokenSource? _consulta;
    private int _pagina = 1;
    internal bool ExigirCodigoInequivoco { get; set; }
    internal string? TipoRequerido { get; set; }
    internal string? EstadoRequerido { get; set; }
    internal Func<ProductoDto, bool>? EsElegible { get; set; }
    internal ProductoDto? Seleccion => (Tabla.SelectedItem as FilaProducto)?.Producto;
    internal CancellationToken Vigencia => _vigencia?.Token ?? new(true);
    internal event EventHandler? ProductoSeleccionado;

    public SelectorProductos() => InitializeComponent();

    private async void Cargar(object sender, RoutedEventArgs e)
    {
        if (_vigencia is not null || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        _vigencia = new();
        Tipo.IsEnabled = TipoRequerido is null;
        Estado.IsEnabled = EstadoRequerido is null;
        await ConsultarAsync(1, inicializar: true);
    }

    private void Descargar(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        GC.SuppressFinalize(this);
    }

    internal Task ActualizarAsync() => ConsultarAsync(_pagina);

    private async void Buscar(object sender, RoutedEventArgs e) => await ConsultarAsync(1);
    private async void CodigoExacto(object sender, RoutedEventArgs e) => await BuscarCodigoAsync();
    private void Escanear(object sender, RoutedEventArgs e) => PrepararEscaneo();

    internal void PrepararEscaneo()
    {
        Texto.Focus();
        Texto.SelectAll();
        Mensaje.Text = "Escanee el código. Si el lector no envía Enter, pulse Enter o Código exacto.";
    }

    internal async Task BuscarCodigoAsync()
    {
        if (string.IsNullOrWhiteSpace(Texto.Text))
        {
            PrepararEscaneo();
            return;
        }

        await ConsultarAsync(1, exacto: true);
        if (!Vigencia.IsCancellationRequested && Texto.IsKeyboardFocused)
        {
            Texto.SelectAll();
        }
    }
    private async void Anterior(object sender, RoutedEventArgs e) => await ConsultarAsync(_pagina - 1);
    private async void Siguiente(object sender, RoutedEventArgs e) => await ConsultarAsync(_pagina + 1);

    private async void BuscarPorTeclado(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await BuscarCodigoAsync();
        }
    }

    private void AbrirSeleccion(object sender, MouseButtonEventArgs e)
    {
        if (Seleccion is not null)
        {
            ProductoSeleccionado?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task ConsultarAsync(int pagina, bool exacto = false, bool inicializar = false)
    {
        if (_vigencia is null || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        _consulta?.Cancel();
        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(Vigencia);
        _consulta = consulta;
        Mensaje.Text = "Cargando productos…";
        PaginaActual.Text = "";
        PaginaAnterior.IsEnabled = PaginaSiguiente.IsEnabled = false;
        Tabla.ItemsSource = null;
        var cliente = new ClienteProductosApi(contexto);
        string texto = Texto.Text.Trim();
        string? tipo = TipoRequerido ?? (Tipo.SelectedItem as ComboBoxItem)?.Tag as string;
        string? estado = EstadoRequerido ?? (Estado.SelectedItem as ComboBoxItem)?.Tag as string;
        string? condicion = (Condicion.SelectedItem as ComboBoxItem)?.Tag as string;
        int? categoria = (Categoria.SelectedItem as OpcionCategoria)?.Id;
        try
        {
            if (inicializar)
            {
                var categorias = await cliente.CategoriasAsync(consulta.Token);
                consulta.Token.ThrowIfCancellationRequested();
                Categoria.ItemsSource = new[] { new OpcionCategoria(null, "Todas las áreas") }
                    .Concat(categorias.Select(item => new OpcionCategoria(item.Id, $"{item.NombreArea} · {item.CodigoPrefijo}")));
                Categoria.SelectedIndex = 0;
            }

            if (exacto)
            {
                var detalle = ExigirCodigoInequivoco
                    ? await cliente.SeleccionarPorCodigoAsync(texto, consulta.Token)
                    : await cliente.DetalleAsync(texto, consulta.Token);
                var producto = detalle.Producto;
                consulta.Token.ThrowIfCancellationRequested();
                bool coincide = (tipo is null || producto.Tipo == tipo) && (estado is null || producto.Estado == estado)
                    && (categoria is null || producto.IdCategoria == categoria)
                    && (condicion is null || producto.EstadoOperativo == condicion)
                    && EsElegible?.Invoke(producto) != false;
                Tabla.ItemsSource = coincide ? new[] { new FilaProducto(producto) } : [];
                Tabla.SelectedIndex = coincide ? 0 : -1;
                Mensaje.Text = coincide ? "Producto seleccionado. Confirme su incorporación en el formulario."
                    : "El producto encontrado no es elegible con los filtros de esta operación.";
                return;
            }

            var resultado = await cliente.BuscarAsync(texto, categoria, tipo, estado, condicion, pagina, consulta.Token);
            consulta.Token.ThrowIfCancellationRequested();
            Tabla.ItemsSource = resultado.Elementos.Select(item => new FilaProducto(item)).ToArray();
            _pagina = resultado.Pagina;
            PaginaAnterior.IsEnabled = _pagina > 1;
            PaginaSiguiente.IsEnabled = _pagina < resultado.TotalPaginas;
            PaginaActual.Text = resultado.Total == 0 ? "" :
                string.Create(CultureInfo.CurrentCulture, $"Página {_pagina} de {resultado.TotalPaginas}");
            Mensaje.Text = resultado.Total == 0 ? "No hay productos con esos filtros." : "";
        }
        catch (ApiClienteException error)
        {
            if (!consulta.IsCancellationRequested)
            {
                Mensaje.Text = exacto && error.EstadoHttp == HttpStatusCode.NotFound
                    ? "No se encontró un producto con ese código." : error.Message;
            }
        }
        catch (OperationCanceledException)
        {
            if (ReferenceEquals(_consulta, consulta) && !Vigencia.IsCancellationRequested)
            {
                Mensaje.Text = "La consulta se canceló.";
            }
        }
        finally
        {
            if (ReferenceEquals(_consulta, consulta))
            {
                _consulta = null;
            }
        }
    }

    private sealed record OpcionCategoria(int? Id, string Texto);
    private sealed record FilaProducto(ProductoDto Producto)
    {
        public string Inventario => Producto.EsActivo ? Producto.Estado
            : string.Create(CultureInfo.CurrentCulture, $"{Producto.CantidadActual:0.##} · {Producto.Estado}");
    }
}
