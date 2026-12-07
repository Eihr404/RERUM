using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Modules.Usuarios.Views;

public partial class UsuarioDialog : Window
{
    public UsuarioDialog(UsuarioDto? usuario = null)
    {
        InitializeComponent();
        Closed += (_, _) => Password.Clear();
        if (usuario is null)
        {
            return;
        }

        Titulo.Text = "Editar cuenta";
        Cedula.Text = usuario.Cedula;
        Cedula.IsReadOnly = true;
        Nombres.Text = usuario.Nombres;
        Telefono.Text = usuario.Telefono;
        Cargo.Text = usuario.Cargo;
        Rol.SelectedIndex = usuario.Rol == "r_admin" ? 0 : 1;
        Rol.IsEnabled = false;
        UsernamePanel.Visibility = Visibility.Collapsed;
        Activo.IsChecked = usuario.Activo;
        SoloLectura.IsChecked = usuario.SoloLectura;
        SoloLectura.Visibility = usuario.Rol == "r_asistente" ? Visibility.Visible : Visibility.Collapsed;
        EsPresidente.IsChecked = usuario.EsPresidente;
        EsPresidente.Visibility = usuario.Rol == "r_admin" ? Visibility.Visible : Visibility.Collapsed;
    }

    public CrearUsuarioRequest? Creacion { get; private set; }

    public ActualizarUsuarioRequest? Actualizacion { get; private set; }

    private void Rol_Loaded(object sender, RoutedEventArgs e)
    {
        Rol.SelectionChanged += (_, _) => ActualizarVisibilidadDePermisos();
        ActualizarVisibilidadDePermisos();
    }

    private void ActualizarVisibilidadDePermisos()
    {
        string rolSeleccionado = ((ComboBoxItem)Rol.SelectedItem).Tag?.ToString() ?? "r_asistente";
        SoloLectura.Visibility = rolSeleccionado == "r_asistente" ? Visibility.Visible : Visibility.Collapsed;
        EsPresidente.Visibility = rolSeleccionado == "r_admin" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        Error.Text = string.Empty;
        if (string.IsNullOrWhiteSpace(Cedula.Text) || string.IsNullOrWhiteSpace(Nombres.Text))
        {
            Error.Text = "Ingrese la cédula y los nombres.";
            return;
        }

        if (UsernamePanel.Visibility == Visibility.Visible)
        {
            if (string.IsNullOrWhiteSpace(Username.Text))
            {
                Error.Text = "Ingrese el nombre de usuario.";
                return;
            }

            if (Password.Password.Length < 12)
            {
                Error.Text = "La contraseña temporal debe tener al menos 12 caracteres.";
                Password.Clear();
                return;
            }

            Creacion = new CrearUsuarioRequest
            {
                Cedula = Cedula.Text.Trim(),
                Nombres = Nombres.Text.Trim(),
                Telefono = Telefono.Text.Trim(),
                Cargo = Cargo.Text.Trim(),
                Rol = ((ComboBoxItem)Rol.SelectedItem).Tag?.ToString() ?? "r_asistente",
                Usuario = Username.Text.Trim(),
                PasswordTemporal = Password.Password,
                EsPresidente = EsPresidente.IsChecked == true
            };
        }
        else
        {
            Actualizacion = new ActualizarUsuarioRequest
            {
                Nombres = Nombres.Text.Trim(),
                Telefono = Telefono.Text.Trim(),
                Cargo = Cargo.Text.Trim(),
                Activo = Activo.IsChecked == true,
                SoloLectura = SoloLectura.IsChecked == true,
                EsPresidente = EsPresidente.Visibility == Visibility.Visible ? EsPresidente.IsChecked == true : null
            };
        }

        Password.Clear();
        DialogResult = true;
    }
}
