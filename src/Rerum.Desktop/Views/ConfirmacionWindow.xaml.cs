using System.Windows;

namespace Rerum.Desktop.Views;

public partial class ConfirmacionWindow : Window
{
    public ConfirmacionWindow(Window propietario, string titulo, string mensaje)
    {
        InitializeComponent();
        Owner = propietario;
        DataContext = new SolicitudConfirmacion(titulo, mensaje);
    }

    private void Confirmar(object sender, RoutedEventArgs e) => DialogResult = true;

    private sealed record SolicitudConfirmacion(string Titulo, string Mensaje);
}
