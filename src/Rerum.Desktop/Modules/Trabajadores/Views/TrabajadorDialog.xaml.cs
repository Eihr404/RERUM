using System.Windows;
using Rerum.Contracts.Catalogos;

namespace Rerum.Desktop.Modules.Trabajadores.Views;

public partial class TrabajadorDialog : Window
{
    public TrabajadorDialog(IEnumerable<AreaTrabajoDto> areas, TrabajadorDto? trabajador = null)
    {
        ArgumentNullException.ThrowIfNull(areas);
        InitializeComponent();
        Area.ItemsSource = areas.ToArray();

        if (trabajador is null)
        {
            Area.SelectedIndex = 0;
            return;
        }

        Titulo.Text = "Editar trabajador";
        Identificacion.Text = trabajador.Identificacion;
        Nombres.Text = trabajador.Nombres;
        Area.SelectedValue = trabajador.IdAreaTrabajo;
        Contacto.Text = trabajador.Contacto;
        Activo.IsChecked = trabajador.Activo;
    }

    public GuardarTrabajadorRequest? Solicitud { get; private set; }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        Error.Text = string.Empty;
        if (string.IsNullOrWhiteSpace(Identificacion.Text)
            || string.IsNullOrWhiteSpace(Nombres.Text)
            || string.IsNullOrWhiteSpace(Contacto.Text)
            || Area.SelectedValue is not int idArea)
        {
            Error.Text = "Ingrese identificación, nombres, contacto y seleccione un área.";
            return;
        }

        Solicitud = new GuardarTrabajadorRequest
        {
            IdAreaTrabajo = idArea,
            Identificacion = Identificacion.Text.Trim(),
            Nombres = Nombres.Text.Trim(),
            Contacto = Contacto.Text.Trim(),
            Activo = Activo.IsChecked == true
        };
        DialogResult = true;
    }
}
