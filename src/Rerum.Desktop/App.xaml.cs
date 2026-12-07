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

        LoginViewModel loginViewModel = new(clienteAuth, almacenSesion, preferencias);
        LoginView loginView = new(loginViewModel);

        bool? resultado = loginView.ShowDialog();
        if (resultado != true || !almacenSesion.EstaAutenticado)
        {
            Shutdown();
            return;
        }

        MainWindow ventanaPrincipal = new(almacenSesion);
        MainWindow = ventanaPrincipal;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        ventanaPrincipal.Show();
    }
}
