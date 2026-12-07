using System.Windows;
using Rerum.Desktop.ViewModels;
using Rerum.Desktop.Views;

namespace Rerum.Desktop;

public partial class MainWindow : Window
{
    internal MainWindow(ConexionViewModel conexion)
    {
        InitializeComponent();
        DataContext = new ShellViewModel(conexion, () => ConfiguracionConexionWindow.Abrir(this, conexion));
        Width = Math.Min(Width, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Min(Height, Math.Max(MinHeight, SystemParameters.WorkArea.Height));
    }
}
