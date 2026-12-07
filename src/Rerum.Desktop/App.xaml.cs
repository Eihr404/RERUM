using System.Windows;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.ViewModels;
using Rerum.Desktop.Views;

namespace Rerum.Desktop;

public sealed partial class App : Application, IDisposable
{
    private readonly ClienteApi _clienteApi = new();
    private ConexionViewModel? _conexion;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var conexion = new ConexionViewModel(AlmacenConfiguracionServidor.CrearLocal(), new ComprobadorConexion(_clienteApi));
        _conexion = conexion;
        await conexion.InicializarAsync();
#if DEBUG
        if (Array.Exists(e.Args, static argumento => argumento == "--previsualizar-ui"))
        {
            MainWindow = new MainWindow(conexion) { Title = "RERUM · Previsualización de desarrollo" };
        }
        else
#endif
        {
            MainWindow = new AccesoPendienteWindow(conexion);
        }

        MainWindow.Show();
        await conexion.VerificarActualAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Dispose();
        base.OnExit(e);
    }

    public void Dispose()
    {
        _conexion?.Cancelar();
        _clienteApi.Dispose();
        GC.SuppressFinalize(this);
    }
}
