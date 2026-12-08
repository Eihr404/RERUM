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
        BotonTransferirPresidencia.Visibility = _viewModel.EsPresidenteActual ? Visibility.Visible : Visibility.Collapsed;
        BotonCrear.Content = _viewModel.PuedeCrearAdministradores ? "Crear cuenta" : "Crear asistente";
        GridUsuarios.SelectionChanged += (_, _) => ActualizarAcciones();
        ActualizarAcciones();
        ActualizarAvisoPresidencia();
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
        UsuarioDialog dialogo = new()
        {
            Owner = Window.GetWindow(this),
            PermitirCrearAdministrador = _viewModel.PuedeCrearAdministradores,
            CrearEnServidorAsync = async solicitud =>
            {
                bool creada = await _viewModel.CrearAsync(solicitud, Vigencia);
                return creada ? null : _viewModel.MensajeError ?? "No se pudo crear la cuenta. Revise los datos e intente de nuevo.";
            }
        };
        dialogo.ShowDialog();
        MostrarError();
    }

    private void ActualizarAcciones()
    {
        if (_viewModel is null || GridUsuarios.SelectedItem is not UsuarioDto usuario)
        {
            BotonCambiarRol.Visibility = Visibility.Collapsed;
            return;
        }
        bool propio = usuario.Id == _viewModel.IdUsuarioActual;
        bool objetivoAdmin = usuario.Rol == "r_admin";
        bool puedeGestionarObjetivo = !usuario.EsPresidente && (propio || !objetivoAdmin || _viewModel.EsPresidenteActual);
        BotonCambiarRol.Visibility = _viewModel.EsPresidenteActual && !propio && !usuario.EsPresidente
            ? Visibility.Visible : Visibility.Collapsed;
        BotonEditar.IsEnabled = puedeGestionarObjetivo;
        BotonEstado.IsEnabled = puedeGestionarObjetivo && !propio;
        BotonRevocar.IsEnabled = puedeGestionarObjetivo && !propio;
        BotonRestablecer.IsEnabled = puedeGestionarObjetivo && !propio;
    }

    private async void CambiarRol_Click(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.EsPresidenteActual || GridUsuarios.SelectedItem is not UsuarioDto usuario
            || usuario.EsPresidente || usuario.Id == _viewModel.IdUsuarioActual)
        {
            return;
        }
        var dialogo = new CambiarRolUsuarioDialog(usuario) { Owner = Window.GetWindow(this) };
        dialogo.ConfirmarCambioAsync = async solicitud =>
        {
            bool cambiado = await _viewModel.CambiarRolAsync(usuario, solicitud, Vigencia);
            MostrarError();
            return cambiado ? null : _viewModel.MensajeError ?? "No se pudo cambiar el rol. Verifique la sesión e inténtelo nuevamente.";
        };
        dialogo.ShowDialog();
    }

    private async void Editar_Click(object sender, RoutedEventArgs e)
    {
        if (GridUsuarios.SelectedItem is not UsuarioDto usuario)
        {
            Mensaje.Text = "Seleccione una cuenta para editar.";
            return;
        }

        UsuarioDialog dialogo = new(usuario, soloPerfilPropio: usuario.Id == _viewModel.IdUsuarioActual)
        {
            Owner = Window.GetWindow(this)
        };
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
            EsPresidente = null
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

    private async void TransferirPresidencia_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null || _cliente is null || _contexto?.Sesion is not { UrlServidor: { } origen, Token: { } token }
            || !_viewModel.EsPresidenteActual)
        {
            return;
        }

        IReadOnlyList<UsuarioDto> administradores;
        try
        {
            administradores = await _cliente.ListarAsync(origen, token, null, "r_admin", true, Vigencia);
        }
        catch (ApiClienteException error)
        {
            Mensaje.Text = error.Message;
            return;
        }

        UsuarioDto actual = _contexto.Sesion.UsuarioActual!;
        UsuarioDto[] candidatos = administradores.Where(item => item.Id != actual.Id && item.Activo
            && item.Rol == "r_admin" && !item.EsPresidente && !item.DebeCambiarPassword).ToArray();
        if (candidatos.Length == 0)
        {
            Mensaje.Text = "No hay otro administrador activo elegible. Verifique que exista una cuenta administradora distinta y habilitada.";
            return;
        }

        var dialogo = new TransferirPresidenciaDialog(actual, candidatos) { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() != true || dialogo.Destinatario is not { } destino || dialogo.PasswordActual is not { } password)
        {
            return;
        }

        var confirmacion = new ConfirmacionWindow(Window.GetWindow(this), "Confirmar transferencia presidencial",
            $"Usted perderá las facultades presidenciales y {destino.Nombres} ({destino.Usuario}) las adquirirá. Su sesión actual se cerrará. Confirme si desea transferir la presidencia.");
        if (confirmacion.ShowDialog() != true || Vigencia.IsCancellationRequested)
        {
            return;
        }

        bool transferida = await _viewModel.TransferirPresidenciaAsync(destino.Id, password, Vigencia);
        dialogo.Limpiar();
        if (!transferida)
        {
            MostrarError();
            return;
        }

        _contexto.GestorSesion?.ManejarNoAutenticado("La presidencia se transfirió correctamente. Inicie sesión nuevamente.");
    }

    private void ActualizarAvisoPresidencia()
    {
        if (_viewModel is null)
        {
            return;
        }
        bool configurada = _viewModel.HayPresidenteActivo;
        AvisoPresidencia.Text = configurada ? string.Empty
            : "No hay un presidente activo. Las facultades presidenciales requieren la designación mediante el procedimiento autorizado de configuración inicial.";
    }

    private void MostrarError()
    {
        Mensaje.Text = _viewModel.MensajeError ?? string.Empty;
        BotonEstado.Content = GridUsuarios.SelectedItem is UsuarioDto { Activo: true }
            ? "Desactivar"
            : "Activar";
    }
}
