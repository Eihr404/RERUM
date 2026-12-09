using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Indicadores;
using Rerum.Desktop.Modules.Adquisiciones;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Views;

public partial class DashboardView : UserControl
{
    private readonly HashSet<string> _imagenesSolicitadas = new(StringComparer.Ordinal);
    public DashboardView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (DataContext is Rerum.Desktop.ViewModels.DashboardViewModel vm)
            {
                _ = vm.CargarAsync();
            }
        };
        IsVisibleChanged += (_, args) =>
        {
            if (DataContext is not Rerum.Desktop.ViewModels.DashboardViewModel vm)
            {
                return;
            }
            if ((bool)args.NewValue)
            {
                _ = vm.CargarAsync();
            }
            else
            {
                vm.CancelarCarga();
            }
        };
    }

    private async void VerProducto(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string codigo } || DataContext is not Rerum.Desktop.ViewModels.DashboardViewModel vm
            || Window.GetWindow(this) is not { } propietario)
        {
            return;
        }

        await AbrirProductoAsync(codigo, vm, propietario, CancellationToken.None);
    }

    private void VerCaducidades(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is not Rerum.Desktop.ViewModels.DashboardViewModel vm
            || Window.GetWindow(this) is not { } propietario || vm.Datos is not { } datos)
        {
            return;
        }

        var dialogo = new VentanaAdquisiciones(propietario, "Caducidades de productos");
        if (datos.AlertasCaducidad.Count == 0)
        {
            dialogo.Cuerpo.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "No hay productos caducados ni pr\u00F3ximos a caducar.",
                TextWrapping = System.Windows.TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 12)
            });
        }
        else
        {
            var tabla = ControlesAdquisiciones.Tabla(("Estado", "Estado"), ("C\u00F3digo", "Codigo"),
                ("Producto", "Nombre"), ("Caducidad", "Caducidad"));
            tabla.ItemsSource = datos.AlertasCaducidad;
            dialogo.Cuerpo.Children.Add(tabla);
            AgregarAccesoProducto(dialogo, tabla, vm, propietario, fila => fila is AlertaCaducidadDto alerta ? alerta.Codigo : null);
        }

        dialogo.AgregarAcciones("", null);
        dialogo.ShowDialog();
    }

    private void VerDiferenciasInventario(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is not Rerum.Desktop.ViewModels.DashboardViewModel vm || !vm.EsAdministrador
            || Window.GetWindow(this) is not { } propietario || vm.Datos is not { } datos)
        {
            return;
        }

        var dialogo = new VentanaAdquisiciones(propietario, "Diferencias de inventario por talla");
        if (datos.DiferenciasInventario.Count == 0)
        {
            dialogo.Cuerpo.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "No hay diferencias entre el stock general y las existencias por talla.",
                TextWrapping = System.Windows.TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 12)
            });
        }
        else
        {
            var tabla = ControlesAdquisiciones.Tabla(("C\u00F3digo", "Codigo"), ("Producto", "Nombre"),
                ("Stock general", "StockGeneral"), ("Suma por talla", "SumaTallas"), ("Diferencia", "Diferencia"));
            tabla.ItemsSource = datos.DiferenciasInventario;
            dialogo.Cuerpo.Children.Add(tabla);
            AgregarAccesoProducto(dialogo, tabla, vm, propietario,
                fila => fila is DiferenciaInventarioDto diferencia ? diferencia.Codigo : null);
        }

        dialogo.AgregarAcciones("", null);
        dialogo.ShowDialog();
    }

    private void AgregarAccesoProducto(VentanaAdquisiciones dialogo, System.Windows.Controls.DataGrid tabla,
        Rerum.Desktop.ViewModels.DashboardViewModel vm, Window propietario, Func<object?, string?> codigo)
    {
        var ver = ControlesAdquisiciones.Boton("Ver producto", async (_, _) =>
        {
            if (codigo(tabla.SelectedItem) is { } seleccionado)
            {
                await AbrirProductoAsync(seleccionado, vm, propietario, CancellationToken.None);
            }
        });
        ver.IsEnabled = false;
        tabla.SelectionChanged += (_, _) => ver.IsEnabled = tabla.SelectedItem is not null;
        tabla.MouseDoubleClick += async (_, _) =>
        {
            if (codigo(tabla.SelectedItem) is { } seleccionado)
            {
                await AbrirProductoAsync(seleccionado, vm, propietario, CancellationToken.None);
            }
        };
        dialogo.Cuerpo.Children.Add(ver);
    }

    private async Task AbrirProductoAsync(string codigo, Rerum.Desktop.ViewModels.DashboardViewModel vm,
        Window propietario, CancellationToken cancellationToken)
    {
        var api = new ClienteProductosApi(vm.Contexto);
        try
        {
            var detalle = await api.DetalleAsync(codigo, cancellationToken);
            bool editar = vm.Contexto.Sesion.UsuarioActual is { Rol: "r_admin", Activo: true, SoloLectura: false }
                && detalle.Producto.Estado != "BAJA";
            var categorias = editar ? await api.CategoriasAsync(cancellationToken) : [];
            var ventana = new ProductoWindow(propietario, detalle, categorias,
                editar ? datos => api.GuardarAsync(codigo, datos, cancellationToken) : null,
                ct => api.ImagenAsync(codigo, ct), cancellationToken);
            ventana.ShowDialog();
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException or IOException)
        {
            Estado.Text = "No se pudo abrir el producto: " + ex.Message;
        }
    }

    private async void CargarMiniatura(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not Image imagen || imagen.DataContext is not AlertaStockDto { Imagen: not null } alerta
            || DataContext is not Rerum.Desktop.ViewModels.DashboardViewModel vm
            || !_imagenesSolicitadas.Add(alerta.Codigo))
        {
            return;
        }

        await ImagenMiniaturaProducto.CargarAsync(imagen, new ClienteProductosApi(vm.Contexto), alerta.Codigo);
    }
}
