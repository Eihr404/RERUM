using System.Windows;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Services;

namespace Rerum.Desktop;

/// <summary>Ventana principal base tras el inicio de sesión.</summary>
public partial class MainWindow : Window
{
    public MainWindow(IAlmacenSesion almacenSesion)
    {
        ArgumentNullException.ThrowIfNull(almacenSesion);

        InitializeComponent();

        UsuarioDto? usuario = almacenSesion.UsuarioActual;
        if (usuario is not null)
        {
            TxtUsuarioConectado.Text = string.IsNullOrWhiteSpace(usuario.Nombres)
                ? usuario.Usuario
                : usuario.Nombres;
            TxtRolConectado.Text = usuario.Rol == "r_admin" ? "Administrador" : "Asistente";
            TxtResumenSesion.Text =
                $"Conectado al servidor {almacenSesion.UrlServidor} como {usuario.Usuario}. " +
                "La gestión de sesión, cierre de sesión y menú de módulos se completarán en los pasos siguientes.";
        }
    }
}
