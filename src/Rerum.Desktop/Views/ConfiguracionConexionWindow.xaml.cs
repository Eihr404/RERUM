using System.ComponentModel;
using System.Windows;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Views;

public partial class ConfiguracionConexionWindow : Window
{
    private readonly ConfiguracionConexionViewModel _modelo;

    private ConfiguracionConexionWindow(Window propietario, ConexionViewModel conexion, MainWindowViewModel? sesion)
    {
        InitializeComponent();
        Owner = propietario;
        DataContext = _modelo = new ConfiguracionConexionViewModel(conexion, ConfirmarCambio,
            sesion is null ? null : sesion.CambiarServidorAsync);
        _modelo.Guardado += ConfirmarGuardado;
        Loaded += EnfocarServidor;
    }

    internal static void Abrir(Window propietario, ConexionViewModel conexion, MainWindowViewModel? sesion = null)
        => new ConfiguracionConexionWindow(propietario, conexion, sesion).ShowDialog();

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel |= _modelo.Guardando;
        base.OnClosing(e);
        if (!e.Cancel)
        {
            _modelo.Guardado -= ConfirmarGuardado;
            _modelo.Cancelar();
        }
    }

    private void EnfocarServidor(object sender, RoutedEventArgs e) => CampoServidor.Focus();

    private void ConfirmarGuardado(object? sender, EventArgs e)
    {
        if (IsVisible)
        {
            DialogResult = true;
        }
    }

    private bool ConfirmarCambio(string mensaje, bool destinoNoDisponible)
        => new ConfirmacionWindow(this, "Cambiar servidor", mensaje,
            destinoNoDisponible ? "_Guardar de todos modos" : "_Confirmar").ShowDialog() == true;
}
