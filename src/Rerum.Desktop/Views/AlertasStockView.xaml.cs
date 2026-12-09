using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Indicadores;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Views;

public partial class AlertasStockView : UserControl, IDisposable
{
    private CancellationTokenSource? _vigencia;
    private bool _cargando;
    private readonly HashSet<string> _imagenesSolicitadas = new(StringComparer.Ordinal);

    public AlertasStockView()
    {
        InitializeComponent();
        Loaded += async (_, _) => await CargarAsync();
        IsVisibleChanged += async (_, args) =>
        {
            if ((bool)args.NewValue)
            {
                await CargarAsync();
            }
            else
            {
                CancelarConsulta();
            }
        };
    }

    private async void Actualizar(object sender, RoutedEventArgs e) => await CargarAsync();

    private async Task CargarAsync()
    {
        if (_cargando || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        _cargando = true;
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = new();
        Estado.Text = "Consultando existencias actuales…";
        try
        {
            var cliente = new ClienteIndicadoresApi(contexto);
            InicioIndicadoresDto inicio = await cliente.InicioAsync(null, null, _vigencia.Token);
            AlertaStockDto[] datos = await cliente.AlertasStockAsync(_vigencia.Token);
            Vencidos.Content = $"Préstamos vencidos: {inicio.PrestamosAtrasados}";
            Caducados.Content = $"Productos caducados: {inicio.ProductosCaducados}";
            PorCaducar.Content = $"Caducan en 30 días: {inicio.ProductosPorCaducar}";
            Pendientes.Content = $"Solicitudes pendientes: {inicio.SolicitudesPendientes}";
            Inconsistencias.Content = $"Diferencias de inventario (existencias por talla): {inicio.InconsistenciasTalla}";
            bool administrador = contexto.Sesion.UsuarioActual?.Rol == "r_admin";
            if (!administrador)
            {
                Pendientes.Content = $"Tus solicitudes pendientes: {inicio.SolicitudesPendientes}";
                Pendientes.Tag = "Préstamos";
            }
            Pendientes.Visibility = Visibility.Visible;
            Inconsistencias.Visibility = administrador ? Visibility.Visible : Visibility.Collapsed;
            Tabla.ItemsSource = datos;
            Vacio.Visibility = datos.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Estado.Text = $"{datos.Length} producto(s), ordenados por menor existencia y nombre.";
        }
        catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or OperationCanceledException)
        {
            if (ex is not OperationCanceledException)
            {
                Estado.Text = "No se pudo consultar las alertas: " + ex.Message;
            }
        }
        finally
        {
            _cargando = false;
        }
    }

    private async void VerProducto(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string codigo } || DataContext is not ContextoModulo contexto
            || Window.GetWindow(this) is not { } propietario)
        {
            return;
        }

        try
        {
            var api = new ClienteProductosApi(contexto);
            CancellationToken ct = _vigencia?.Token ?? CancellationToken.None;
            var detalle = await api.DetalleAsync(codigo, ct);
            bool editar = contexto.Sesion.UsuarioActual is { Rol: "r_admin", Activo: true, SoloLectura: false }
                && detalle.Producto.Estado != "BAJA";
            var categorias = editar ? await api.CategoriasAsync(ct) : [];
            var ventana = new ProductoWindow(propietario, detalle, categorias,
                editar ? datos => api.GuardarAsync(codigo, datos, ct) : null,
                token => api.ImagenAsync(codigo, token), ct);
            ventana.ShowDialog();
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException)
        {
            Estado.Text = "No se pudo abrir el producto: " + ex.Message;
        }
    }

    private void IrModulo(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string destino }
            && Window.GetWindow(this)?.DataContext is Rerum.Desktop.ViewModels.ShellViewModel shell)
        {
            shell.NavegarA(destino, ReferenceEquals(sender, Vencidos) ? "ATRASADO" : null);
        }
    }

    private async void CargarMiniatura(object sender, RoutedEventArgs e)
    {
        if (sender is not Image imagen || imagen.DataContext is not AlertaStockDto { Imagen: not null } alerta
            || DataContext is not ContextoModulo contexto || !_imagenesSolicitadas.Add(alerta.Codigo))
        {
            return;
        }

        await ImagenMiniaturaProducto.CargarAsync(imagen, new ClienteProductosApi(contexto), alerta.Codigo,
            _vigencia?.Token ?? CancellationToken.None);
    }

    public void Dispose()
    {
        CancelarConsulta();
        GC.SuppressFinalize(this);
    }

    private void CancelarConsulta()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
    }
}
