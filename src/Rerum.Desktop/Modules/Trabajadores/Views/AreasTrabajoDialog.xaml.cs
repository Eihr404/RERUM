using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.Views;

namespace Rerum.Desktop.Modules.Trabajadores.Views;

public partial class AreasTrabajoDialog : Window
{
    private readonly ContextoModulo _contexto;
    private readonly CancellationToken _vigencia;

    internal AreasTrabajoDialog(ContextoModulo contexto, IReadOnlyList<AreaTrabajoDto> areas, CancellationToken vigencia)
    {
        InitializeComponent();
        _contexto = contexto;
        _vigencia = vigencia;
        Areas.ItemsSource = areas;
    }

    private void Seleccionar(object sender, SelectionChangedEventArgs e)
        => Nombre.Text = (Areas.SelectedItem as AreaTrabajoDto)?.Nombre ?? string.Empty;

    private async void Crear(object sender, RoutedEventArgs e) => await EjecutarAsync(HttpMethod.Post);
    private async void Renombrar(object sender, RoutedEventArgs e) => await EjecutarAsync(HttpMethod.Put);
    private async void Eliminar(object sender, RoutedEventArgs e)
    {
        if (Areas.SelectedItem is AreaTrabajoDto area &&
            new ConfirmacionWindow(this, "Eliminar área de trabajo", $"¿Eliminar el área vacía {area.Nombre}?").ShowDialog() == true)
        {
            await EjecutarAsync(HttpMethod.Delete);
        }
    }

    private async Task EjecutarAsync(HttpMethod metodo)
    {
        if (_contexto.Sesion is not { UrlServidor: { } origen, Token: { } token })
        {
            return;
        }

        string ruta = "/trabajadores/areas";
        if (metodo != HttpMethod.Post)
        {
            if (Areas.SelectedItem is not AreaTrabajoDto area)
            {
                Mensaje.Text = "Selecciona un área de trabajo.";
                return;
            }

            ruta += $"/{area.Id}";
        }

        Acciones.IsEnabled = false;
        try
        {
            object? datos = metodo == HttpMethod.Delete ? null : new GuardarAreaRequest { Nombre = Nombre.Text.Trim() };
            await _contexto.Cliente.EnviarAsync<object>(metodo, origen, ruta, token, datos, _vigencia);
            if (IsVisible)
            {
                DialogResult = true;
            }
        }
        catch (ApiClienteException error)
        {
            Mensaje.Text = error.Message;
        }
        catch (OperationCanceledException)
        {
            Mensaje.Text = "La operación se canceló. Vuelva a consultar antes de reintentar.";
        }
        finally
        {
            Acciones.IsEnabled = true;
        }
    }
}
