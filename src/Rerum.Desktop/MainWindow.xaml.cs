using System.Windows;
using System.Windows.Threading;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Modules.Usuarios.Views;
using Rerum.Desktop.Services;
using Rerum.Desktop.ViewModels;
using Rerum.Desktop.Views;

namespace Rerum.Desktop;

public partial class MainWindow : Window
{
    internal MainWindow(ConexionViewModel conexion, MainWindowViewModel? sesion = null)
    {
        InitializeComponent();
        DataContext = new ShellViewModel(conexion, () =>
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
            if (sesion?.PuedeConfigurarServidor != false)
            {
                ConfiguracionConexionWindow.Abrir(this, conexion, sesion);
            }
        }, sesion);
        Width = Math.Min(Width, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Min(Height, Math.Max(MinHeight, SystemParameters.WorkArea.Height));
        if (sesion is null)
        {
            return;
        }

        var temporizador = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        temporizador.Tick += (_, _) =>
        {
            if (sesion.VerificarSesionCommand.CanExecute(null))
            {
                sesion.VerificarSesionCommand.Execute(null);
            }
        };
        bool cerrada = false;
        EventHandler<SesionFinalizadaEventArgs> finalizar = (_, evento) => Dispatcher.BeginInvoke(() =>
        {
            if (!cerrada)
            {
                MotivoSalida = evento;
                Close();
            }
        });
        sesion.SesionFinalizada += finalizar;
        Closed += (_, _) =>
        {
            cerrada = true;
            temporizador.Stop();
            sesion.SesionFinalizada -= finalizar;
        };
        temporizador.Start();
    }

    internal SesionFinalizadaEventArgs? MotivoSalida { get; private set; }
}
