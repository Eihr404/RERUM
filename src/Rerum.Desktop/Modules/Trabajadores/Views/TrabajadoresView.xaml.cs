using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Modules.Trabajadores.Services;
using Rerum.Desktop.Modules.Trabajadores.ViewModels;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Trabajadores.Views;

public sealed partial class TrabajadoresView : UserControl, IDisposable
{
    private CancellationTokenSource? _vigencia;
    private CancellationToken Vigencia => _vigencia?.Token ?? new CancellationToken(canceled: true);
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

    private void OnUnloaded(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        Contenido.DataContext = null;
    }


    private async Task InicializarAsync()
    {
        if (_vigencia is not null)
        {
            return;
        }

        if (DataContext is not ContextoModulo contexto)
        {
            Mensaje.Text = "Inicie sesión para consultar los trabajadores.";
            return;
        }

        _vigencia = new CancellationTokenSource();
        _viewModel = new TrabajadoresViewModel(new ClienteTrabajadoresApi(contexto.Cliente), contexto.Sesion);
        Contenido.DataContext = _viewModel;
        await _viewModel.CargarAsync(Vigencia);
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
        await viewModel.CargarAsync(Vigencia);
        ActualizarAreas();
        MostrarEstado();
    }

    private async void Areas_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ContextoModulo contexto || _viewModel is not { PuedeEscribir: true } modelo)
        {
            return;
        }

        var dialogo = new AreasTrabajoDialog(contexto, modelo.Areas, Vigencia) { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true && !Vigencia.IsCancellationRequested)
        {
            await modelo.CargarAsync(Vigencia);
            ActualizarAreas();
            MostrarEstado();
        }
    }

    private async void Crear_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not { PuedeEscribir: true } modelo || Window.GetWindow(this) is not { } propietario)
        {
            return;
        }

        CancellationToken vigencia = Vigencia;
        TrabajadorDialog dialogo = new(modelo.Areas) { Owner = propietario };
        if (dialogo.ShowDialog() == true && dialogo.Solicitud is not null && !vigencia.IsCancellationRequested)
        {
            await modelo.CrearAsync(dialogo.Solicitud, vigencia);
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

        if (!viewModel.PuedeEscribir || Window.GetWindow(this) is not { } propietario)
        {
            return;
        }

        CancellationToken vigencia = Vigencia;
        TrabajadorDialog dialogo = new(viewModel.Areas, trabajador) { Owner = propietario };
        if (dialogo.ShowDialog() == true && dialogo.Solicitud is not null && !vigencia.IsCancellationRequested)
        {
            await viewModel.ActualizarAsync(trabajador.Id, dialogo.Solicitud, vigencia);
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
        }, Vigencia);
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
