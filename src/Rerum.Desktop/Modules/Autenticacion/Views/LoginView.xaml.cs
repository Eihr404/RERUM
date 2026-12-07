using System.Windows;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;

namespace Rerum.Desktop.Modules.Autenticacion.Views;

/// <summary>Ventana de inicio de sesión y cambio obligatorio de contraseña.</summary>
public partial class LoginView : Window
{
    private readonly LoginViewModel _viewModel;

    public LoginView(LoginViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        _viewModel.LoginCompletado += OnLoginCompletado;
        _viewModel.LimpiarPasswordsSolicitado += OnLimpiarPasswordsSolicitado;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.Usuario))
        {
            TxtUsuario.Focus();
        }
        else
        {
            TxtPassword.Focus();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.LoginCompletado -= OnLoginCompletado;
        _viewModel.LimpiarPasswordsSolicitado -= OnLimpiarPasswordsSolicitado;
        LimpiarCajasPassword();
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
        => _viewModel.Password = TxtPassword.Password;

    private void OnPasswordNuevaChanged(object sender, RoutedEventArgs e)
        => _viewModel.PasswordNueva = TxtPasswordNueva.Password;

    private void OnConfirmacionPasswordChanged(object sender, RoutedEventArgs e)
        => _viewModel.ConfirmacionPassword = TxtConfirmarPassword.Password;

    private void OnLimpiarPasswordsSolicitado(object? sender, EventArgs e)
        => LimpiarCajasPassword();

    private void OnLoginCompletado(object? sender, EventArgs e)
    {
        LimpiarCajasPassword();
        DialogResult = true;
    }

    private void LimpiarCajasPassword()
    {
        TxtPassword.Clear();
        TxtPasswordNueva.Clear();
        TxtConfirmarPassword.Clear();
    }
}
