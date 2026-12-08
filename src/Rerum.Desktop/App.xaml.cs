using System.Windows;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Modules.Autenticacion.Views;
using Rerum.Desktop.Services;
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
            MainWindow.Show();
            await conexion.VerificarActualAsync();
            return;
        }
#endif
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var almacen = new AlmacenSesionEnMemoria();
        var cliente = new ClienteAutenticacionApi(_clienteApi, conexion.ObtenerTokenDestino);
        var gestor = new GestorSesionCliente(cliente, almacen);
        conexion.DestinoCambiado += (_, _) =>
        {
            if (almacen.EstaAutenticado)
            {
                gestor.ManejarNoAutenticado("El servidor cambió. Inicia sesión nuevamente.");
            }
        };

        var preferencias = new PreferenciasUsuarioLocal();
        string? aviso = null;
        _ = conexion.VerificarActualAsync();
        while (true)
        {
            var modelo = new LoginViewModel(cliente, almacen, preferencias)
            {
                UrlServidor = conexion.Configuracion?.DireccionBase.AbsoluteUri ?? string.Empty
            };
            modelo.EstablecerMensajeAviso(aviso);
            var login = new LoginView(modelo, ventana =>
            {
                ConfiguracionConexionWindow.Abrir(ventana, conexion);
                modelo.ActualizarDestino(conexion.Configuracion?.DireccionBase);
            });
            MainWindow = login;
            if (login.ShowDialog() != true || !almacen.EstaAutenticado)
            {
                await gestor.CerrarSesionAsync();
                break;
            }

            SesionFinalizadaEventArgs? salida;
            using (var sesion = new MainWindowViewModel(almacen, gestor))
            using (var auditoria = new AuditoriaViewModel(_clienteApi, almacen, gestor))
            {
                var modulos = new ContextoModulo(new ClienteModuloApi(_clienteApi, conexion.ObtenerTokenDestino, almacen, gestor), almacen, gestor);
                var shell = new MainWindow(conexion, sesion, auditoria, modulos);
                MainWindow = shell;
                shell.ShowDialog();
                salida = shell.MotivoSalida;
            }

            if (salida is null)
            {
                await gestor.CerrarSesionAsync();
                break;
            }

            aviso = salida.Mensaje;
        }

        Shutdown();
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
