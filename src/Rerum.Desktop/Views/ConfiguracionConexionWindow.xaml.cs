using System.ComponentModel;
using System.Windows;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Views;

public partial class ConfiguracionConexionWindow : Window
{
    private readonly ConfiguracionConexionViewModel _modelo;

    private ConfiguracionConexionWindow(Window propietario, ConexionViewModel conexion)
    {
        InitializeComponent();
        Owner = propietario;
        DataContext = _modelo = new ConfiguracionConexionViewModel(conexion);
        _modelo.Guardado += ConfirmarGuardado;
        Loaded += EnfocarServidor;
    }

    internal static void Abrir(Window propietario, ConexionViewModel conexion)
        => new ConfiguracionConexionWindow(propietario, conexion).ShowDialog();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel)
        {
            _modelo.Guardado -= ConfirmarGuardado;
            _modelo.Cancelar();
        }
    }

    private void EnfocarServidor(object sender, RoutedEventArgs e) => CampoServidor.Focus();

    private void ConfirmarGuardado(object? sender, EventArgs e) => DialogResult = true;
}
