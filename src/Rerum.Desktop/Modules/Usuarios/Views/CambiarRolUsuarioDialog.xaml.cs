using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Modules.Usuarios.Views;

public partial class CambiarRolUsuarioDialog : Window
{
    public CambiarRolUsuarioDialog(UsuarioDto usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        InitializeComponent();
        Identidad.Text = $"{usuario.Nombres} · {usuario.Cedula} · {usuario.Usuario}";
        RolActual.Text = $"Rol actual: {(usuario.Rol == "r_admin" ? "Administrador" : "Asistente")}";
        RolNuevo.SelectedIndex = usuario.Rol == "r_admin" ? 0 : 1;
        SoloLectura.IsChecked = usuario.SoloLectura;
        RolNuevo.SelectionChanged += (_, _) =>
            ActualizarModoSoloLectura();
        ActualizarModoSoloLectura();
        Closed += (_, _) => Password.Clear();
    }

    public CambiarRolUsuarioRequest? Solicitud { get; private set; }

    public Func<CambiarRolUsuarioRequest, Task<string?>>? ConfirmarCambioAsync { get; set; }

    public void Limpiar()
    {
        Password.Clear();
        Solicitud = null;
    }

    private void ActualizarModoSoloLectura()
    {
        SoloLectura.Visibility = RolNuevo.SelectedItem is ComboBoxItem { Tag: "r_asistente" }
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Confirmar_Click(object sender, RoutedEventArgs e)
    {
        Error.Text = string.Empty;
        if (string.IsNullOrWhiteSpace(Password.Password))
        {
            Error.Text = "Confirme la operación con su contraseña actual.";
            return;
        }
        CambiarRolUsuarioRequest solicitud = new()
        {
            Rol = (RolNuevo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty,
            SoloLectura = SoloLectura.Visibility == Visibility.Visible && SoloLectura.IsChecked == true,
            PasswordActual = Password.Password
        };
        if (ConfirmarCambioAsync is null)
        {
            Solicitud = solicitud;
            DialogResult = true;
            return;
        }

        Confirmar.IsEnabled = false;
        try
        {
            string? mensajeError = await ConfirmarCambioAsync(solicitud);
            if (mensajeError is null)
            {
                Solicitud = solicitud;
                DialogResult = true;
                return;
            }

            Error.Text = mensajeError;
            Password.Clear();
            Password.Focus();
        }
        finally
        {
            if (IsVisible)
            {
                Confirmar.IsEnabled = true;
            }
        }
    }
}
