using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Views;
using static Rerum.Desktop.Modules.Adquisiciones.ControlesAdquisiciones;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal static class DistribuirCompraPorTallas
{
    internal static VentanaAdquisiciones Crear(Window propietario,
        IReadOnlyList<(DetalleCompraDto Linea, DetalleProductoDto Producto)> lineas,
        IReadOnlyList<TallaDto> catalogo, Func<AprobarCompraRequest, Task> aprobar)
    {
        var ventana = new VentanaAdquisiciones(propietario, "Distribuir y aprobar compra");
        ventana.Cuerpo.Children.Add(new TextBlock
        {
            Text = "Distribuya por completo cada detalle. Las existencias finales son estimadas hasta confirmar.",
            TextWrapping = TextWrapping.Wrap
        });
        var editores = new List<(DetalleCompraDto Linea, EditorTallasCompra Editor, TextBlock Estado)>();
        Button? confirmar = null;
        foreach (var (linea, producto) in lineas)
        {
            var grupo = new StackPanel { Margin = new Thickness(0, 12, 0, 12) };
            var titulo = new TextBlock { Text = $"{producto.Producto.Nombre} · {linea.CodigoBarras}" };
            titulo.SetResourceReference(FrameworkElement.StyleProperty, "TituloSeccion");
            grupo.Children.Add(titulo);
            var tabla = Tabla(("Talla vigente", "Nombre"), ("Existencias", "Cantidad"));
            tabla.ItemsSource = producto.Tallas;
            tabla.MaxHeight = 160;
            grupo.Children.Add(tabla);
            var editor = new EditorTallasCompra(catalogo, [], ventana, producto.Tallas);
            editor.Cambio += (_, _) => Actualizar();
            grupo.Children.Add(editor);
            var estado = new TextBlock { TextWrapping = TextWrapping.Wrap };
            grupo.Children.Add(estado);
            ventana.Cuerpo.Children.Add(grupo);
            editores.Add((linea, editor, estado));
        }

        confirmar = ventana.AgregarAcciones("Aprobar compra", async () =>
        {
            if (editores.Any(item => item.Editor.Total != item.Linea.Cantidad))
            {
                return ventana.MostrarError("Distribuciones", "Complete la distribución de todos los detalles.");
            }

            if (new ConfirmacionWindow(ventana, "Aprobar compra",
                "Se ingresarán las cantidades de todos los detalles de esta compra.").ShowDialog() != true)
            {
                return false;
            }

            var datos = editores.Select(item => new DistribucionDetalleCompraRequest(item.Linea.Id,
                item.Editor.ObtenerTallas())).ToArray();
            await aprobar(new AprobarCompraRequest(datos));
            return true;
        });
        Actualizar();
        return ventana;

        void Actualizar()
        {
            foreach (var (linea, editor, estado) in editores)
            {
                estado.Text = string.Create(CultureInfo.CurrentCulture,
                    $"Total registrado: {linea.Cantidad:0.##} · Distribuido: {editor.Total} · Diferencia: {linea.Cantidad - editor.Total:0.##}");
            }

            if (confirmar is not null)
            {
                confirmar.IsEnabled = editores.Count > 0 && editores.All(item => item.Editor.Total == item.Linea.Cantidad);
            }
        }
    }
}
