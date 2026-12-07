using System.Net.Http;
using System.Windows;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Modules.Autenticacion.Views;
using Rerum.Desktop.Services;

namespace Rerum.Desktop;

/// <summary>Punto de entrada de la aplicación WPF.</summary>
public partial class App : Application
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        AlmacenSesionEnMemoria almacenSesion = new();
        PreferenciasUsuarioLocal preferencias = new();
        ClienteAutenticacionApi clienteAuth = new(Http);
        GestorSesionCliente gestorSesion = new(clienteAuth, almacenSesion);

        string? avisoLogin = null;

        while (true)
        {
            LoginViewModel loginViewModel = new(clienteAuth, almacenSesion, preferencias);
            loginViewModel.EstablecerMensajeAviso(avisoLogin);

            LoginView loginView = new(loginViewModel);
            bool? resultadoLogin = loginView.ShowDialog();

            if (resultadoLogin != true || !almacenSesion.EstaAutenticado)
            {
                almacenSesion.Limpiar();
                break;
            }

            using MainWindowViewModel mainViewModel = new(almacenSesion, gestorSesion);
            MainWindow ventanaPrincipal = new(mainViewModel, gestorSesion, almacenSesion);
            MainWindow = ventanaPrincipal;
            ventanaPrincipal.ShowDialog();
            MainWindow = null;

            if (ventanaPrincipal.MotivoSalida is null)
            {
                break;
            }

            avisoLogin = ventanaPrincipal.MotivoSalida.Motivo == MotivoCierreSesion.ExpiradaORevocada
                ? ventanaPrincipal.MotivoSalida.Mensaje
                : null;
        }

        Shutdown();
    }
}
