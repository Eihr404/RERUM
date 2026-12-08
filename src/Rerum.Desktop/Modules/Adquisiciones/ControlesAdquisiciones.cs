using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal static class ControlesAdquisiciones
{
    internal static Button Boton(string texto, RoutedEventHandler ejecutar, string estilo = "BotonSecundario")
    {
        var boton = new Button { Content = texto, Margin = new Thickness(0, 0, 8, 4) };
        boton.SetResourceReference(FrameworkElement.StyleProperty, estilo);
        boton.Click += ejecutar;
        return boton;
    }

    internal static DataGrid Tabla(params (string Titulo, string Campo)[] columnas)
    {
        var tabla = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridSelectionMode.Single, MaxHeight = 400 };
        foreach (var (titulo, campo) in columnas)
        {
            tabla.Columns.Add(new DataGridTextColumn { Header = titulo, Binding = new Binding(campo) });
        }

        return tabla;
    }

    internal static T Campo<T>(Panel panel, string titulo, T control) where T : Control
    {
        panel.Children.Add(new Label { Content = titulo, Target = control });
        panel.Children.Add(control);
        return control;
    }

    internal static ComboBox Opciones<T>(IEnumerable<T> elementos, string texto, string valor)
        => new() { ItemsSource = elementos, DisplayMemberPath = texto, SelectedValuePath = valor };

    internal static TextBox Texto(int maximo, string? valor = null)
        => new() { MaxLength = maximo, Text = valor ?? "" };

    internal static bool Decimal(string texto, out decimal valor)
        => decimal.TryParse(texto.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out valor)
            && valor >= 0 && valor <= 99999999.99m && decimal.Round(valor, 2) == valor;

    internal static bool EnteroOpcional(string texto, out int? valor)
    {
        valor = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        if (!int.TryParse(texto.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out int numero))
        {
            return false;
        }

        valor = numero;
        return true;
    }
}

internal sealed class VentanaAdquisiciones : Window
{
    private bool _guardando;
    private readonly Dictionary<string, Control> _campos = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Control> _resaltados = [];

    internal void VincularError(string campo, Control control) => _campos[campo] = control;

    internal bool MostrarError(string campo, string mensaje)
    {
        MostrarErrores(new Dictionary<string, string[]> { [campo] = [mensaje] });
        return false;
    }

    private void MostrarErrores(IReadOnlyDictionary<string, string[]> errores)
    {
        Mensaje.Text = string.Join(Environment.NewLine, errores.SelectMany(item => item.Value));
        foreach (var campo in errores.Keys)
        {
            if (_campos.TryGetValue(campo, out var control))
            {
                control.SetResourceReference(Control.BorderBrushProperty, "Error");
                _resaltados.Add(control);
            }
        }
    }
    internal TextBlock Mensaje { get; } = new() { TextWrapping = TextWrapping.Wrap };
    internal StackPanel Cuerpo { get; } = new() { Margin = new Thickness(20) };

    internal VentanaAdquisiciones(Window owner, string titulo)
    {
        Owner = owner;
        Title = titulo;
        Width = 760;
        Height = 650;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Fondo");
        Content = new ScrollViewer { Content = Cuerpo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var encabezado = new TextBlock { Text = titulo };
        encabezado.SetResourceReference(FrameworkElement.StyleProperty, "TituloPagina");
        Cuerpo.Children.Add(encabezado);
        Closing += (_, args) => args.Cancel = _guardando;
    }

    internal Button? AgregarAcciones(string accion, Func<Task<bool>>? ejecutar = null)
    {
        Cuerpo.Children.Add(Mensaje);
        var botones = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var cancelar = ControlesAdquisiciones.Boton("Cerrar", (_, _) => DialogResult = false);
        cancelar.IsCancel = true;
        botones.Children.Add(cancelar);
        Button? aceptar = null;
        if (ejecutar is not null)
        {
            aceptar = ControlesAdquisiciones.Boton(accion, async (_, _) => await GuardarAsync(ejecutar), "BotonPrimario");
            botones.Children.Add(aceptar);
        }

        Cuerpo.Children.Add(botones);
        return aceptar;
    }

    private async Task GuardarAsync(Func<Task<bool>> ejecutar)
    {
        Mensaje.Text = "";
        foreach (var control in _resaltados)
        {
            control.ClearValue(Control.BorderBrushProperty);
        }

        _resaltados.Clear();
        bool ok = false;
        Cuerpo.IsEnabled = false;
        _guardando = true;
        try
        {
            ok = await ejecutar();
        }
        catch (ApiClienteException error)
        {
            if (error.Errores.Count > 0)
            {
                MostrarErrores(error.Errores);
            }
            else
            {
                Mensaje.Text = error.Message;
            }
        }
        catch (OperationCanceledException)
        {
            Mensaje.Text = "Operación cancelada. Consulte los datos antes de reintentar.";
        }
        finally
        {
            _guardando = false;
            Cuerpo.IsEnabled = true;
        }

        if (ok)
        {
            DialogResult = true;
        }
    }
}
