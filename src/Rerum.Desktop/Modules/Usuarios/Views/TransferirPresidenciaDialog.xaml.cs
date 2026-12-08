using System.Windows;
using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Modules.Usuarios.Views;

public partial class TransferirPresidenciaDialog : Window
{
    public TransferirPresidenciaDialog(UsuarioDto actual, IReadOnlyList<UsuarioDto> candidatos)
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(candidatos);
        InitializeComponent();
        PresidenteActual.Text = $"Presidente actual: {actual.Nombres} ({actual.Usuario}). La transferencia revoca su sesión activa.";
        Destinatarios.ItemsSource = candidatos;
        Destinatarios.SelectionChanged += (_, _) => ActualizarCuenta();
        Destinatarios.SelectedIndex = candidatos.Count == 1 ? 0 : -1;
        ActualizarCuenta();
        Closed += (_, _) => Password.Clear();
    }

    public UsuarioDto? Destinatario => Destinatarios.SelectedItem as UsuarioDto;

    public string? PasswordActual { get; private set; }

    public void Limpiar()
    {
        Password.Clear();
        PasswordActual = null;
    }

    private void ActualizarCuenta()
    {
        CuentaDestino.Text = Destinatario is { } destino ? $"Cuenta: {destino.Usuario}" : "Seleccione una cuenta.";
    }

    private void Continuar_Click(object sender, RoutedEventArgs e)
    {
        Error.Text = string.Empty;
        if (Destinatario is null)
        {
            Error.Text = "Seleccione un administrador destinatario.";
            return;
        }
        if (string.IsNullOrEmpty(Password.Password))
        {
            Error.Text = "Ingrese su contraseña actual para confirmar.";
            return;
        }
        PasswordActual = Password.Password;
        DialogResult = true;
    }
}
