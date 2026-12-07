using System.Windows;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Views;

public partial class AccesoPendienteWindow : Window
{
    private readonly ConexionViewModel _conexion;

    internal AccesoPendienteWindow(ConexionViewModel conexion)
    {
        InitializeComponent();
        DataContext = _conexion = conexion;
    }

    private void ConfigurarServidor(object sender, RoutedEventArgs e) => ConfiguracionConexionWindow.Abrir(this, _conexion);
}
