using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Modules.Trabajadores.Services;
using Rerum.Desktop.Modules.Trabajadores.ViewModels;
using Rerum.Desktop.Services;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Modules.Trabajadores.Views;

public partial class TrabajadoresView : UserControl
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private TrabajadoresViewModel? _viewModel;

    public TrabajadoresView()
    {
        InitializeComponent();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (IsVisible)
        {
            await InicializarAsync();
        }
    }

    private async void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            await InicializarAsync();
        }
    }

    private async Task InicializarAsync()
    {
        if (_viewModel is not null)
        {
            return;
        }

        if (DataContext is not ShellViewModel { Sesion: { } sesion })
        {
            Mensaje.Text = "Inicie sesión para consultar los trabajadores.";
            return;
        }

        _viewModel = new TrabajadoresViewModel(new ClienteTrabajadoresApi(Http), sesion.AlmacenSesion);
        Contenido.DataContext = _viewModel;
        await _viewModel.CargarAsync();
        ActualizarAreas();
        MostrarEstado();
    }

    private async void Buscar_Click(object sender, RoutedEventArgs e)
    {
        TrabajadoresViewModel viewModel = ObtenerViewModel();
        viewModel.Buscar = FiltroBuscar.Text;
        viewModel.IdAreaFiltro = FiltroArea.SelectedItem is ComboBoxItem
            ? null
            : (FiltroArea.SelectedItem as AreaTrabajoDto)?.Id;
        viewModel.ActivoFiltro = ((FiltroEstado.SelectedItem as ComboBoxItem)?.Tag?.ToString()) switch
        {
            "activo" => true,
            "inactivo" => false,
            _ => null
        };
        await viewModel.CargarAsync();
        ActualizarAreas();
        MostrarEstado();
    }

    private async void Crear_Click(object sender, RoutedEventArgs e)
    {
        TrabajadoresViewModel viewModel = ObtenerViewModel();
        TrabajadorDialog dialogo = new(viewModel.Areas) { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true && dialogo.Solicitud is not null)
        {
            await viewModel.CrearAsync(dialogo.Solicitud);
            MostrarEstado();
        }
    }

    private async void Editar_Click(object sender, RoutedEventArgs e)
    {
        TrabajadoresViewModel viewModel = ObtenerViewModel();
        if (TablaTrabajadores.SelectedItem is not TrabajadorDto trabajador)
        {
            Mensaje.Text = "Seleccione un trabajador para editar.";
            return;
        }

        TrabajadorDialog dialogo = new(viewModel.Areas, trabajador) { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true && dialogo.Solicitud is not null)
        {
            await viewModel.ActualizarAsync(trabajador.Id, dialogo.Solicitud);
            MostrarEstado();
        }
    }

    private async void Estado_Click(object sender, RoutedEventArgs e)
    {
        TrabajadoresViewModel viewModel = ObtenerViewModel();
        if (TablaTrabajadores.SelectedItem is not TrabajadorDto trabajador)
        {
            Mensaje.Text = "Seleccione un trabajador para cambiar su estado.";
            return;
        }

        string accion = trabajador.Activo ? "desactivar" : "activar";
        MessageBoxResult confirmacion = MessageBox.Show(
            Window.GetWindow(this),
            $"¿Desea {accion} a {trabajador.Nombres}?",
            "Confirmar cambio de estado",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirmacion != MessageBoxResult.Yes)
        {
            return;
        }

        await viewModel.ActualizarAsync(trabajador.Id, new GuardarTrabajadorRequest
        {
            IdAreaTrabajo = trabajador.IdAreaTrabajo,
            Identificacion = trabajador.Identificacion,
            Nombres = trabajador.Nombres,
            Contacto = trabajador.Contacto,
            Activo = !trabajador.Activo
        });
        MostrarEstado();
    }

    private void ActualizarAreas()
    {
        TrabajadoresViewModel viewModel = ObtenerViewModel();
        int? seleccionada = (FiltroArea.SelectedItem as AreaTrabajoDto)?.Id;
        FiltroArea.Items.Clear();
        FiltroArea.Items.Add(new ComboBoxItem { Content = "Todas las áreas", Tag = string.Empty });
        foreach (AreaTrabajoDto area in viewModel.Areas)
        {
            FiltroArea.Items.Add(area);
        }

        FiltroArea.SelectedItem = seleccionada is null
            ? FiltroArea.Items[0]
            : viewModel.Areas.FirstOrDefault(area => area.Id == seleccionada) ?? FiltroArea.Items[0];
    }

    private void MostrarEstado()
    {
        Mensaje.Text = _viewModel?.MensajeError ?? string.Empty;
        BotonEstado.Content = TablaTrabajadores.SelectedItem is TrabajadorDto { Activo: true }
            ? "Desactivar"
            : "Activar";
    }

    private TrabajadoresViewModel ObtenerViewModel()
        => _viewModel ?? throw new InvalidOperationException("La vista de trabajadores aún no está inicializada.");
}
