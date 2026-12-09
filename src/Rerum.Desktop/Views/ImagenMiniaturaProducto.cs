using System.IO;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Rerum.Contracts.Indicadores;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Views;

internal static class ImagenMiniaturaProducto
{
    public static async Task CargarAsync(Image imagen, ClienteProductosApi cliente, string codigo,
        CancellationToken cancellationToken = default)
    {
        if (imagen.DataContext is not AlertaStockDto { Imagen: not null } alerta || alerta.Codigo != codigo)
        {
            return;
        }

        try
        {
            ImagenProductoDto respuesta = await cliente.ImagenAsync(codigo, cancellationToken);
            if (imagen.DataContext is not AlertaStockDto actual || actual.Codigo != codigo || !imagen.IsLoaded)
            {
                return;
            }

            using var flujo = new MemoryStream(respuesta.Contenido, writable: false);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = flujo;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 64;
            bitmap.EndInit();
            bitmap.Freeze();
            imagen.Source = bitmap;
        }
        catch (Exception error) when (error is ApiClienteException or OperationCanceledException
            or IOException or NotSupportedException or ArgumentException)
        {
            // La alerta conserva el texto del producto aunque no pueda mostrarse la miniatura.
        }
    }
}
