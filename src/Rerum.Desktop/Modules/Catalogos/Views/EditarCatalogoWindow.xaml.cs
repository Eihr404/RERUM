using System.Windows;
using Rerum.Desktop.Services;
using Rerum.Desktop.Views;

namespace Rerum.Desktop.Modules.Catalogos.Views;

internal sealed partial class EditarCatalogoWindow : Window
{
    private readonly Func<string, string, Task> _guardar;
    private readonly string? _prefijoAnterior;
    private bool _ocupado;

    public EditarCatalogoWindow(Window propietario, CatalogoInventario catalogo, FilaCatalogo? fila,
        Func<string, string, Task> guardar)
    {
        InitializeComponent();
        Owner = propietario;
        _guardar = guardar;
        Title = fila is null ? "Nuevo registro" : "Editar registro";
        Nombre.Text = fila?.Nombre ?? string.Empty;
        Prefijo.Text = fila?.Prefijo ?? string.Empty;
        _prefijoAnterior = catalogo == CatalogoInventario.Categorias ? fila?.Prefijo : null;
        GrupoPrefijo.Visibility = catalogo == CatalogoInventario.Categorias ? Visibility.Visible : Visibility.Collapsed;
        Nombre.MaxLength = catalogo switch { CatalogoInventario.Categorias => 100, CatalogoInventario.Medidas => 50, _ => 40 };
        Closing += (_, e) => e.Cancel = _ocupado;
    }

    private async void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (_ocupado)
        {
            return;
        }

        Error.Text = string.Empty;
        NombreError.Text = (string.IsNullOrWhiteSpace(Nombre.Text) || Nombre.Text.Any(char.IsControl)) ? "Ingrese un nombre." : string.Empty;
        PrefijoError.Text = GrupoPrefijo.Visibility == Visibility.Visible && (string.IsNullOrWhiteSpace(Prefijo.Text) || Prefijo.Text.Any(char.IsControl))
            ? "Ingrese un prefijo." : string.Empty;
        if (NombreError.Text.Length > 0 || PrefijoError.Text.Length > 0)
        {
            return;
        }

        if (_prefijoAnterior is not null && !string.Equals(_prefijoAnterior, Prefijo.Text.Trim(), StringComparison.Ordinal)
            && new ConfirmacionWindow(this, "Cambiar prefijo",
                "El cambio se aplicará a los códigos nuevos. Los códigos existentes se conservan.").ShowDialog() != true)
        {
            return;
        }

        _ocupado = true;
        Formulario.IsEnabled = false;
        bool guardado = false;
        try
        {
            await _guardar(Nombre.Text, Prefijo.Text);
            guardado = true;
        }
        catch (ApiClienteException ex)
        {
            Error.Text = ex.Message;
        }
        catch (OperationCanceledException)
        {
            Error.Text = "La operación se canceló. Consulte el catálogo antes de volver a guardar.";
        }
        finally
        {
            _ocupado = false;
            Formulario.IsEnabled = true;
        }

        if (guardado)
        {
            DialogResult = true;
        }
    }
}
