using System.Windows;
using System.Windows.Controls;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Views;

public partial class AuditoriaView : UserControl
{
    private AuditoriaViewModel? _modelo;

    public AuditoriaView() => InitializeComponent();

    private async void AlCargar(object sender, RoutedEventArgs e)
    {
        if (DataContext is AuditoriaViewModel modelo)
        {
            _modelo = modelo;
            await modelo.ActivarAsync();
        }
    }

    private void AlDescargar(object sender, RoutedEventArgs e)
    {
        _modelo?.Desactivar();
        _modelo = null;
    }
}
