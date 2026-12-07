using System.Windows;

namespace Rerum.Desktop.Views;

public partial class ConfirmacionWindow : Window
{
    public ConfirmacionWindow(Window propietario, string titulo, string mensaje, string accion = "_Confirmar")
    {
        InitializeComponent();
        Owner = propietario;
        DataContext = new SolicitudConfirmacion(titulo, mensaje, accion);
    }

    private void Confirmar(object sender, RoutedEventArgs e) => DialogResult = true;

    private sealed record SolicitudConfirmacion(string Titulo, string Mensaje, string Accion);
}
