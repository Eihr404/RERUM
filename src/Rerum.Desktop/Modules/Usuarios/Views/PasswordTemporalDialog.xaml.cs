using System.Windows;

namespace Rerum.Desktop.Modules.Usuarios.Views;

public partial class PasswordTemporalDialog : Window
{
    public PasswordTemporalDialog()
    {
        InitializeComponent();
        Closed += (_, _) => Password.Clear();
    }

    public string? PasswordTemporal { get; private set; }

    public void Limpiar()
    {
        Password.Clear();
        PasswordTemporal = null;
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        Error.Text = string.Empty;
        if (Password.Password.Length < 12)
        {
            Error.Text = "La contraseña debe tener al menos 12 caracteres.";
            Password.Clear();
            return;
        }

        PasswordTemporal = Password.Password;
        DialogResult = true;
    }
}
