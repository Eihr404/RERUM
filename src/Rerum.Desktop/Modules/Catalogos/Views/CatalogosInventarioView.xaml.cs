using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Catalogos.Views;

internal sealed partial class CatalogosInventarioView : UserControl, IDisposable
{
    private CancellationTokenSource? _vigencia;
    private CancellationTokenSource? _consulta;
    private ClienteCatalogosApi? _cliente;
    private string _filtro = string.Empty;
    private int _pagina = 1;
    private int _totalPaginas;
    private bool _cargando;
    private CatalogoInventario Catalogo => (CatalogoInventario)Math.Max(0, Catalogos.SelectedIndex);
    private bool PuedeEditar => DataContext is ContextoModulo { Sesion.UsuarioActual: { Rol: "r_admin", Activo: true, SoloLectura: false } };

    public CatalogosInventarioView() => InitializeComponent();

    private async void Cargar(object sender, RoutedEventArgs e)
    {
        if (_vigencia is null && DataContext is ContextoModulo contexto)
        {
            _vigencia = new();
            _cliente = new(contexto);
            await ConsultarAsync(1);
        }
    }

    private void Descargar(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        _cliente = null;
        GC.SuppressFinalize(this);
    }

    private async void CambiarCatalogo(object sender, SelectionChangedEventArgs e)
    {
        if (_vigencia is not null && ReferenceEquals(e.Source, Catalogos))
        {
            Filtro.Clear();
            _filtro = string.Empty;
            await ConsultarAsync(1);
        }
    }

    private async void Buscar(object sender, RoutedEventArgs e)
    {
        _filtro = Filtro.Text;
        await ConsultarAsync(1);
    }

    private async void Anterior(object sender, RoutedEventArgs e) => await ConsultarAsync(_pagina - 1);

    private async void Siguiente(object sender, RoutedEventArgs e) => await ConsultarAsync(_pagina + 1);

    private void CambiarSeleccion(object sender, SelectionChangedEventArgs e) => ActualizarBotones();

    private async Task ConsultarAsync(int pagina)
    {
        if (_vigencia is not { } vigencia || _cliente is not { } cliente)
        {
            return;
        }

        _consulta?.Cancel();
        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(vigencia.Token);
        _consulta = consulta;
        _cargando = true;
        Estado.Text = "Cargando registros…";
        Pagina.Text = string.Empty;
        Registros.ItemsSource = null;
        ColumnaPrefijo.Visibility = Catalogo == CatalogoInventario.Categorias ? Visibility.Visible : Visibility.Collapsed;
        ActualizarBotones();
        try
        {
            var modelo = new CatalogosInventarioViewModel(cliente);
            await modelo.CargarAsync(Catalogo, _filtro, pagina, consulta.Token);
            consulta.Token.ThrowIfCancellationRequested();
            var resultado = modelo.Resultado;
            Registros.ItemsSource = resultado.Elementos;
            _pagina = resultado.Pagina;
            _totalPaginas = resultado.TotalPaginas;
            Pagina.Text = _totalPaginas == 0 ? string.Empty
                : string.Create(CultureInfo.CurrentCulture, $"Página {_pagina} de {_totalPaginas}");
            Estado.Text = modelo.Mensaje;
        }
        catch (OperationCanceledException)
        {
            // La vista, la búsqueda o el destino ya no están vigentes.
        }
        finally
        {
            if (ReferenceEquals(_consulta, consulta))
            {
                _consulta = null;
                _cargando = false;
                ActualizarBotones();
            }
        }
    }

    private void ActualizarBotones()
    {
        bool tienePermiso = PuedeEditar;
        Nuevo.Visibility = tienePermiso ? Visibility.Visible : Visibility.Collapsed;
        EditarRegistro.Visibility = Nuevo.Visibility;
        Nuevo.IsEnabled = !_cargando && tienePermiso;
        EditarRegistro.IsEnabled = Nuevo.IsEnabled && Registros.SelectedItem is FilaCatalogo;
        PaginaAnterior.IsEnabled = !_cargando && _pagina > 1;
        PaginaSiguiente.IsEnabled = !_cargando && _pagina < _totalPaginas;
    }

    private async void Crear(object sender, RoutedEventArgs e) => await AbrirEditorAsync(null);

    private async void Editar(object sender, RoutedEventArgs e)
    {
        if (Registros.SelectedItem is FilaCatalogo fila)
        {
            await AbrirEditorAsync(fila);
        }
    }

    private async Task AbrirEditorAsync(FilaCatalogo? fila)
    {
        if (!PuedeEditar || _cargando || _cliente is not { } cliente || _vigencia is not { } vigencia
            || Window.GetWindow(this) is not { } propietario)
        {
            return;
        }

        CatalogoInventario catalogo = Catalogo;
        CancellationToken ct = vigencia.Token;
        var editor = new EditarCatalogoWindow(propietario, catalogo, fila,
            (nombre, prefijo) => cliente.GuardarAsync(catalogo, fila?.Id, nombre, prefijo, ct));

        if (editor.ShowDialog() == true && !ct.IsCancellationRequested)
        {
            await ConsultarAsync(fila is null ? 1 : _pagina);
            if (!ct.IsCancellationRequested && Estado.Text.Length == 0)
            {
                Estado.Text = "Registro guardado.";
            }
        }
    }
}
