using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Usuarios.Services;
using Rerum.Desktop.Modules.Usuarios.ViewModels;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Usuarios.Views;

public partial class UsuariosView : Window
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly UsuariosViewModel _viewModel;

    public UsuariosView(IAlmacenSesion sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        InitializeComponent();
        _viewModel = new UsuariosViewModel(new ClienteUsuariosApi(Http), sesion);
        DataContext = _viewModel;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.CargarAsync();
        MostrarError();
    }

    private async void Buscar_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.NombreFiltro = FiltroNombre.Text;
        _viewModel.RolFiltro = ((ComboBoxItem)FiltroRol.SelectedItem).Tag?.ToString();
        _viewModel.ActivoFiltro = ((ComboBoxItem)FiltroEstado.SelectedItem).Tag?.ToString() switch
        {
            "activo" => true,
            "inactivo" => false,
            _ => null
        };
        await _viewModel.CargarAsync();
        MostrarError();
    }

    private void Filtro_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            Buscar_Click(sender, e);
        }
    }

    private async void Crear_Click(object sender, RoutedEventArgs e)
    {
        UsuarioDialog dialogo = new() { Owner = this };
        if (dialogo.ShowDialog() == true && dialogo.Creacion is not null)
        {
            await _viewModel.CrearAsync(dialogo.Creacion);
            MostrarError();
        }
    }

    private async void Editar_Click(object sender, RoutedEventArgs e)
    {
        if (GridUsuarios.SelectedItem is not UsuarioDto usuario)
        {
            Mensaje.Text = "Seleccione una cuenta para editar.";
            return;
        }

        UsuarioDialog dialogo = new(usuario) { Owner = this };
        if (dialogo.ShowDialog() == true && dialogo.Actualizacion is not null)
        {
            await _viewModel.ActualizarAsync(usuario, dialogo.Actualizacion);
            MostrarError();
        }
    }

    private async void Estado_Click(object sender, RoutedEventArgs e)
    {
        if (GridUsuarios.SelectedItem is not UsuarioDto usuario)
        {
            Mensaje.Text = "Seleccione una cuenta para cambiar su estado.";
            return;
        }

        string accion = usuario.Activo ? "desactivar" : "activar";
        if (MessageBox.Show(
                $"¿Desea {accion} la cuenta {usuario.Usuario}?",
                "Confirmar cambio de estado",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        await _viewModel.ActualizarAsync(usuario, new ActualizarUsuarioRequest
        {
            Nombres = usuario.Nombres,
            Telefono = usuario.Telefono,
            Cargo = usuario.Cargo,
            Activo = !usuario.Activo,
            SoloLectura = usuario.SoloLectura,
            EsPresidente = usuario.EsPresidente
        });
        MostrarError();
    }

    private async void Restablecer_Click(object sender, RoutedEventArgs e)
    {
        if (GridUsuarios.SelectedItem is not UsuarioDto usuario)
        {
            Mensaje.Text = "Seleccione una cuenta para restablecer su contraseña.";
            return;
        }

        PasswordTemporalDialog dialogo = new() { Owner = this };
        if (dialogo.ShowDialog() == true && dialogo.PasswordTemporal is not null)
        {
            await _viewModel.RestablecerPasswordAsync(usuario, dialogo.PasswordTemporal);
            dialogo.Limpiar();
            MostrarError();
        }
    }

    private void MostrarError()
    {
        Mensaje.Text = _viewModel.MensajeError ?? string.Empty;
        BotonEstado.Content = GridUsuarios.SelectedItem is UsuarioDto { Activo: true }
            ? "Desactivar"
            : "Activar";
    }
}
