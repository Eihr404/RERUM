using System.Windows;
using System.Windows.Controls;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Productos;

internal sealed partial class ProductosView : UserControl
{
    public ProductosView()
    {
        InitializeComponent();
        Selector.ProductoSeleccionado += Abrir;
    }

    private async void Abrir(object? sender, EventArgs e)
    {
        if (!Detalle.IsEnabled || Selector.Seleccion is not { } fila
            || DataContext is not ContextoModulo contexto || Window.GetWindow(this) is not { } propietario)
        {
            return;
        }

        CancellationToken ct = Selector.Vigencia;
        var cliente = new ClienteProductosApi(contexto);
        Detalle.IsEnabled = false;
        Mensaje.Text = "Cargando detalle…";
        try
        {
            var producto = await cliente.DetalleAsync(fila.CodigoBarras, ct);
            bool editar = contexto.Sesion.UsuarioActual is { Rol: "r_admin", Activo: true, SoloLectura: false }
                && producto.Producto.Estado != "BAJA";
            var categorias = editar ? await cliente.CategoriasAsync(ct) : [];
            ct.ThrowIfCancellationRequested();
            Mensaje.Text = "";
            var ventana = new ProductoWindow(propietario, producto, categorias,
                editar ? datos => cliente.GuardarAsync(fila.CodigoBarras, datos, ct) : null,
                token => cliente.ImagenAsync(fila.CodigoBarras, token), ct);
            if (ventana.ShowDialog() == true && !ct.IsCancellationRequested)
            {
                await Selector.ActualizarAsync();
            }
        }
        catch (ApiClienteException error)
        {
            Mensaje.Text = error.Message;
        }
        catch (OperationCanceledException)
        {
            Mensaje.Text = "Se canceló la consulta del detalle.";
        }
        finally
        {
            Detalle.IsEnabled = true;
        }
    }
}
