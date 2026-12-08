using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Usuarios.Services;
using Rerum.Desktop.Modules.Usuarios.ViewModels;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.Views;

namespace Rerum.Desktop.Modules.Usuarios.Views;

public sealed partial class UsuariosView : UserControl, IDisposable
{
    private UsuariosViewModel _viewModel = null!;
    private ClienteUsuariosApi? _cliente;
    private ContextoModulo? _contexto;
    private CancellationTokenSource? _vigencia;
    private CancellationToken Vigencia => _vigencia?.Token ?? new CancellationToken(canceled: true);

    public UsuariosView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_vigencia is not null || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        _vigencia = new CancellationTokenSource();
        _contexto = contexto;
        _cliente = new ClienteUsuariosApi(contexto.Cliente);
        _viewModel = new UsuariosViewModel(_cliente, contexto.Sesion);
        Contenido.DataContext = _viewModel;
        await _viewModel.CargarAsync(Vigencia);
        MostrarError();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        _viewModel?.Usuarios.Clear();
        Contenido.DataContext = null;
        _contexto = null;
        _cliente = null;
    }

    private async void Revocar_Click(object sender, RoutedEventArgs e)
    {
        if (GridUsuarios.SelectedItem is not UsuarioDto usuario
            || _contexto?.Sesion is not { UrlServidor: { } origen, Token: { } token }
            || _cliente is not { } cliente)
        {
            return;
        }

        var confirmacion = new ConfirmacionWindow(Window.GetWindow(this), "Revocar sesiones",
            $"¿Deseas revocar las sesiones de {usuario.Usuario}?");
        if (confirmacion.ShowDialog() != true || Vigencia.IsCancellationRequested)
        {
            return;
        }

        try
        {
            await cliente.RevocarAsync(origen, token, usuario.Id, Vigencia);
            Mensaje.Text = "Revocación solicitada.";
        }
        catch (ApiClienteException error)
        {
            Mensaje.Text = error.Message;
        }
        catch (OperationCanceledException)
        {
        }
    }


    private async void Buscar_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.NombreFiltro = FiltroNombre.Text;
        _viewModel.RolFiltro = (FiltroRol.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        _viewModel.ActivoFiltro = (FiltroEstado.SelectedItem as ComboBoxItem)?.Tag?.ToString() switch
        {
            "activo" => true,
            "inactivo" => false,
            _ => null
        };
        await _viewModel.CargarAsync(Vigencia);
        MostrarError();
    }

    private void Filtro_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_vigencia is not null)
        {
            Buscar_Click(sender, e);
        }
    }

    private async void Crear_Click(object sender, RoutedEventArgs e)
    {
        UsuarioDialog dialogo = new() { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true && dialogo.Creacion is not null)
        {
            await _viewModel.CrearAsync(dialogo.Creacion, Vigencia);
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

        UsuarioDialog dialogo = new(usuario) { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true && dialogo.Actualizacion is not null)
        {
            await _viewModel.ActualizarAsync(usuario, dialogo.Actualizacion, Vigencia);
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
            EsPresidente = usuario.Activo ? null : usuario.EsPresidente
        }, Vigencia);
        MostrarError();
    }

    private async void Restablecer_Click(object sender, RoutedEventArgs e)
    {
        if (GridUsuarios.SelectedItem is not UsuarioDto usuario)
        {
            Mensaje.Text = "Seleccione una cuenta para restablecer su contraseña.";
            return;
        }

        PasswordTemporalDialog dialogo = new() { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true && dialogo.PasswordTemporal is not null)
        {
            await _viewModel.RestablecerPasswordAsync(usuario, dialogo.PasswordTemporal, Vigencia);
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
