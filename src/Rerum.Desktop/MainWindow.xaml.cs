using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Modules.Usuarios.Views;
using Rerum.Desktop.Services;

namespace Rerum.Desktop;

/// <summary>Ventana principal con monitoreo de sesión activa y cierre controlado.</summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan IntervaloVerificacion = TimeSpan.FromSeconds(60);

    private readonly MainWindowViewModel _viewModel;
    private readonly IGestorSesionCliente _gestorSesion;
    private readonly IAlmacenSesion _almacenSesion;
    private readonly DispatcherTimer _temporizador;

    private bool _cerradaPorSesion;

    public MainWindow(
        MainWindowViewModel viewModel,
        IGestorSesionCliente gestorSesion,
        IAlmacenSesion almacenSesion)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(gestorSesion);
        ArgumentNullException.ThrowIfNull(almacenSesion);

        InitializeComponent();

        _viewModel = viewModel;
        _gestorSesion = gestorSesion;
        _almacenSesion = almacenSesion;
        DataContext = _viewModel;

        _viewModel.SesionFinalizada += OnSesionFinalizada;

        _temporizador = new DispatcherTimer
        {
            Interval = IntervaloVerificacion
        };
        _temporizador.Tick += OnTemporizadorTick;
        _temporizador.Start();

        Closing += OnVentanaClosing;
        Closed += OnVentanaClosed;
    }

    public SesionFinalizadaEventArgs? MotivoSalida { get; private set; }

    private void OnAbrirUsuariosClick(object sender, RoutedEventArgs e)
    {
        if (_almacenSesion.UsuarioActual is not { Rol: "r_admin", SoloLectura: false })
        {
            return;
        }

        UsuariosView ventanaUsuarios = new(_almacenSesion) { Owner = this };
        ventanaUsuarios.ShowDialog();
    }

    private void OnTemporizadorTick(object? sender, EventArgs e)
    {
        if (_viewModel.VerificarSesionCommand.CanExecute(null))
        {
            _viewModel.VerificarSesionCommand.Execute(null);
        }
    }

    private void OnSesionFinalizada(object? sender, SesionFinalizadaEventArgs e)
    {
        _cerradaPorSesion = true;
        MotivoSalida = e;
        _temporizador.Stop();
        Close();
    }

    private void OnVentanaClosing(object? sender, CancelEventArgs e)
    {
        _temporizador.Stop();

        if (!_cerradaPorSesion && _almacenSesion.EstaAutenticado)
        {
            _viewModel.SesionFinalizada -= OnSesionFinalizada;

            try
            {
                using CancellationTokenSource cts = new(TimeSpan.FromSeconds(2));
                Task.Run(() => _gestorSesion.CerrarSesionAsync(cts.Token), CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
            }
            catch (OperationCanceledException)
            {
                _almacenSesion.Limpiar();
            }
        }
    }

    private void OnVentanaClosed(object? sender, EventArgs e)
    {
        _temporizador.Tick -= OnTemporizadorTick;
        _viewModel.SesionFinalizada -= OnSesionFinalizada;
        _viewModel.Dispose();
    }
}
