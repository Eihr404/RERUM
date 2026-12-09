using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Views;

internal sealed record ConsultaModulo(ContextoModulo Contexto, string Ruta);

public sealed partial class ConsultaOperacionesView : UserControl, IDisposable
{
    private CancellationTokenSource? _vigencia;
    private RespaldosViewModel? _modelo;

    public ConsultaOperacionesView() => InitializeComponent();

    private async void AlCargar(object sender, RoutedEventArgs e) => await IniciarAsync();

    private async void AlCambiarModulo(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await IniciarAsync();
        }
    }

    private async Task IniciarAsync()
    {
        Dispose();
        if (DataContext is not ConsultaModulo { Ruta: "/respaldos" } consulta)
        {
            return;
        }

        _vigencia = new CancellationTokenSource();
        _modelo = new RespaldosViewModel(consulta.Contexto);
        _modelo.PropertyChanged += AlCambiarEstado;
        Panel.DataContext = _modelo;
        ActualizarAcciones();
        await _modelo.ConsultarAsync(_vigencia.Token);
    }

    private async void Actualizar(object sender, RoutedEventArgs e)
    {
        if (_modelo is { } modelo && _vigencia is { } vigencia)
        {
            await modelo.ConsultarAsync(vigencia.Token);
        }
    }

    private async void Generar(object sender, RoutedEventArgs e)
    {
        if (_modelo is { } modelo && _vigencia is { } vigencia)
        {
            await modelo.CrearAsync(vigencia.Token);
        }
    }

    private async void Comprobar(object sender, RoutedEventArgs e)
    {
        if (_modelo is { } modelo && _vigencia is { } vigencia
            && Tabla.SelectedItem is RespaldosViewModel.FilaRespaldo fila)
        {
            await modelo.VerificarAsync(fila.Id, vigencia.Token);
        }
    }

    private async void MostrarPolitica(object sender, RoutedEventArgs e)
    {
        if (_modelo is { } modelo && _vigencia is { } vigencia)
        {
            await modelo.ConsultarPoliticaAsync(vigencia.Token);
        }
    }

    private async void Restaurar(object sender, RoutedEventArgs e)
    {
        if (_modelo is not { EsPresidente: true, PuedeEscribir: true, Ocupado: false } modelo
            || _vigencia is not { } vigencia || Tabla.SelectedItem is not RespaldosViewModel.FilaRespaldo fila)
        {
            return;
        }

        var password = new PasswordBox { Margin = new Thickness(0, 8, 0, 8) };
        var aceptar = new Button { Content = "Autorizar ensayo", IsDefault = true };
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "Confirme su contraseña presidencial para el ensayo aislado." });
        panel.Children.Add(password);
        panel.Children.Add(aceptar);
        var dialogo = new Window
        {
            Owner = Window.GetWindow(this),
            Title = "Ensayo aislado",
            Content = panel,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        aceptar.Click += (_, _) => dialogo.DialogResult = true;
        try
        {
            if (dialogo.ShowDialog() == true && !vigencia.IsCancellationRequested)
            {
                Task ensayo = modelo.EnsayarAsync(fila.Id, password.Password, vigencia.Token);
                password.Clear();
                await ensayo;
            }
        }
        finally
        {
            password.Clear();
        }
    }

    private void AlCambiarEstado(object? sender, PropertyChangedEventArgs e) => ActualizarAcciones();

    private void AlSeleccionar(object sender, SelectionChangedEventArgs e) => ActualizarAcciones();

    private void ActualizarAcciones()
    {
        if (Tabla is null || Acciones is null)
        {
            return;
        }

        Acciones.IsEnabled = _modelo is { Ocupado: false };
        bool escritura = _modelo?.PuedeEscribir == true;
        bool presidente = _modelo?.EsPresidente == true;
        Crear.Visibility = escritura ? Visibility.Visible : Visibility.Collapsed;
        Verificar.Visibility = escritura ? Visibility.Visible : Visibility.Collapsed;
        Ensayar.Visibility = escritura && presidente ? Visibility.Visible : Visibility.Collapsed;
        Politica.Visibility = presidente ? Visibility.Visible : Visibility.Collapsed;
        Verificar.IsEnabled = Tabla.SelectedItem is RespaldosViewModel.FilaRespaldo;
        Ensayar.IsEnabled = Tabla.SelectedItem is RespaldosViewModel.FilaRespaldo { Disponible: true };
    }

    private void AlDescargar(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        if (_modelo is not null)
        {
            _modelo.PropertyChanged -= AlCambiarEstado;
            _modelo = null;
        }

        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        Panel.DataContext = null;
        GC.SuppressFinalize(this);
    }
}
