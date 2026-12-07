using System.Windows.Input;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Comun;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Autenticacion.ViewModels;

/// <summary>ViewModel de inicio de sesión y cambio obligatorio de contraseña temporal.</summary>
public sealed class LoginViewModel : BaseViewModel
{
    public const int LongitudMinimaPassword = 12;

    private readonly IClienteAutenticacionApi _cliente;
    private readonly IAlmacenSesion _almacenSesion;
    private readonly IPreferenciasUsuarioLocal _preferencias;

    private string _usuario = string.Empty;
    private string _password = string.Empty;
    private string _passwordNueva = string.Empty;
    private string _confirmacionPassword = string.Empty;
    private string _passwordTemporalActual = string.Empty;
    private string _urlServidor;
    private bool _recordarUsuario = true;
    private bool _mostrarConfiguracionServidor;
    private bool _modoCambioPassword;
    private bool _estaOcupado;
    private string? _mensajeError;
    private string? _mensajeEstadoServidor;
    private bool _servidorVerificado;

    public LoginViewModel(
        IClienteAutenticacionApi cliente,
        IAlmacenSesion almacenSesion,
        IPreferenciasUsuarioLocal preferencias)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ArgumentNullException.ThrowIfNull(almacenSesion);
        ArgumentNullException.ThrowIfNull(preferencias);

        _cliente = cliente;
        _almacenSesion = almacenSesion;
        _preferencias = preferencias;

        PreferenciasLocalesDto guardadas = _preferencias.Cargar();
        if (!string.IsNullOrWhiteSpace(guardadas.UltimoUsuario))
        {
            _usuario = guardadas.UltimoUsuario;
        }

        _urlServidor = ConfiguracionCliente.ObtenerUrlInicial(_preferencias);

        IniciarSesionCommand = new ComandoAsincrono(IniciarSesionAsync, () => !EstaOcupado && !ModoCambioPassword);
        CambiarPasswordCommand = new ComandoAsincrono(CambiarPasswordAsync, () => !EstaOcupado && ModoCambioPassword);
        ProbarConexionCommand = new ComandoAsincrono(ProbarConexionAsync, () => !EstaOcupado);
        CancelarCambioPasswordCommand = new ComandoAsincrono(CancelarCambioPasswordAsync, () => !EstaOcupado && ModoCambioPassword);
        AlternarConfiguracionServidorCommand = new ComandoAsincrono(() =>
        {
            MostrarConfiguracionServidor = !MostrarConfiguracionServidor;
            return Task.CompletedTask;
        });
    }

    public event EventHandler? LoginCompletado;

    public event EventHandler? LimpiarPasswordsSolicitado;

    public string Usuario
    {
        get => _usuario;
        set => EstablecerPropiedad(ref _usuario, value);
    }

    public string Password
    {
        get => _password;
        set => EstablecerPropiedad(ref _password, value);
    }

    public string PasswordNueva
    {
        get => _passwordNueva;
        set => EstablecerPropiedad(ref _passwordNueva, value);
    }

    public string ConfirmacionPassword
    {
        get => _confirmacionPassword;
        set => EstablecerPropiedad(ref _confirmacionPassword, value);
    }

    public string UrlServidor
    {
        get => _urlServidor;
        set
        {
            if (EstablecerPropiedad(ref _urlServidor, value))
            {
                _servidorVerificado = false;
                MensajeEstadoServidor = null;
            }
        }
    }

    public bool RecordarUsuario
    {
        get => _recordarUsuario;
        set => EstablecerPropiedad(ref _recordarUsuario, value);
    }

    public bool MostrarConfiguracionServidor
    {
        get => _mostrarConfiguracionServidor;
        set => EstablecerPropiedad(ref _mostrarConfiguracionServidor, value);
    }

    public bool ModoCambioPassword
    {
        get => _modoCambioPassword;
        private set
        {
            if (EstablecerPropiedad(ref _modoCambioPassword, value))
            {
                NotificarCambio(nameof(TituloPantalla));
                NotificarCambio(nameof(SubtituloPantalla));
                NotificarCambio(nameof(TextoBotonPrincipal));
                ActualizarComandos();
            }
        }
    }

    public bool EstaOcupado
    {
        get => _estaOcupado;
        private set
        {
            if (EstablecerPropiedad(ref _estaOcupado, value))
            {
                ActualizarComandos();
            }
        }
    }

    public string? MensajeError
    {
        get => _mensajeError;
        private set
        {
            if (EstablecerPropiedad(ref _mensajeError, value))
            {
                NotificarCambio(nameof(TieneError));
            }
        }
    }

    public bool TieneError => !string.IsNullOrWhiteSpace(MensajeError);

    public string? MensajeEstadoServidor
    {
        get => _mensajeEstadoServidor;
        private set
        {
            if (EstablecerPropiedad(ref _mensajeEstadoServidor, value))
            {
                NotificarCambio(nameof(TieneEstadoServidor));
            }
        }
    }

    public bool TieneEstadoServidor => !string.IsNullOrWhiteSpace(MensajeEstadoServidor);

    public bool ServidorVerificado
    {
        get => _servidorVerificado;
        private set => EstablecerPropiedad(ref _servidorVerificado, value);
    }

    public string TituloPantalla => ModoCambioPassword
        ? "Cambio obligatorio de contraseña"
        : "Iniciar sesión";

    public string SubtituloPantalla => ModoCambioPassword
        ? "Esta cuenta usa una contraseña temporal. Defina una nueva de al menos 12 caracteres para continuar."
        : "Ingrese su usuario y contraseña para acceder al inventario.";

    public string TextoBotonPrincipal => EstaOcupado
        ? (ModoCambioPassword ? "Guardando contraseña..." : "Verificando acceso...")
        : (ModoCambioPassword ? "Guardar nueva contraseña" : "Ingresar");

    public ICommand IniciarSesionCommand { get; }

    public ICommand CambiarPasswordCommand { get; }

    public ICommand ProbarConexionCommand { get; }

    public ICommand CancelarCambioPasswordCommand { get; }

    public ICommand AlternarConfiguracionServidorCommand { get; }

    public void EstablecerMensajeAviso(string? mensaje)
        => MensajeError = string.IsNullOrWhiteSpace(mensaje) ? null : mensaje;

    public async Task ProbarConexionAsync()
    {
        MensajeError = null;
        if (!ConfiguracionCliente.TryNormalizarUrl(UrlServidor, out Uri? uri) || uri is null)
        {
            ServidorVerificado = false;
            MensajeEstadoServidor = "Ingrese una dirección válida (ejemplo: http://localhost:5246).";
            return;
        }

        EstaOcupado = true;
        try
        {
            bool disponible = await _cliente.VerificarServidorAsync(uri).ConfigureAwait(true);
            ServidorVerificado = disponible;
            MensajeEstadoServidor = disponible
                ? $"Servidor RERUM verificado en {uri.ToString().TrimEnd('/')}."
                : "No se pudo verificar el servidor RERUM en esa dirección.";
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    public async Task IniciarSesionAsync()
    {
        MensajeError = null;

        if (!ConfiguracionCliente.TryNormalizarUrl(UrlServidor, out Uri? uri) || uri is null)
        {
            MensajeError = "La dirección del servidor no es válida. Use http:// o https://.";
            MostrarConfiguracionServidor = true;
            return;
        }

        string usuarioLimpio = Usuario.Trim();
        if (string.IsNullOrWhiteSpace(usuarioLimpio) || string.IsNullOrEmpty(Password))
        {
            MensajeError = "Debe ingresar su usuario y contraseña.";
            return;
        }

        string passwordIngresada = Password;
        LimpiarCamposPassword();

        EstaOcupado = true;
        NotificarCambio(nameof(TextoBotonPrincipal));
        try
        {
            bool identidadValida = await _cliente.VerificarServidorAsync(uri).ConfigureAwait(true);
            ServidorVerificado = identidadValida;
            if (!identidadValida)
            {
                MensajeError = "No se pudo verificar la identidad del servidor RERUM antes de enviar credenciales.";
                MostrarConfiguracionServidor = true;
                return;
            }

            LoginResponse respuesta = await _cliente.IniciarSesionAsync(
                    uri,
                    new LoginRequest
                    {
                        Usuario = usuarioLimpio,
                        Password = passwordIngresada
                    })
                .ConfigureAwait(true);

            _almacenSesion.Establecer(respuesta.Token, respuesta.Usuario, uri);
            _preferencias.Guardar(new PreferenciasLocalesDto
            {
                UltimoUsuario = RecordarUsuario ? respuesta.Usuario.Usuario : null,
                UrlServidor = uri.ToString().TrimEnd('/')
            });

            if (respuesta.DebeCambiarPassword || respuesta.Usuario.DebeCambiarPassword)
            {
                _passwordTemporalActual = passwordIngresada;
                ModoCambioPassword = true;
                return;
            }

            LoginCompletado?.Invoke(this, EventArgs.Empty);
        }
        catch (ApiClienteException ex)
        {
            MensajeError = ex.Message;
        }
        finally
        {
            passwordIngresada = string.Empty;
            EstaOcupado = false;
            NotificarCambio(nameof(TextoBotonPrincipal));
        }
    }

    public async Task CambiarPasswordAsync()
    {
        MensajeError = null;

        if (!_almacenSesion.EstaAutenticado
            || _almacenSesion.UrlServidor is null
            || string.IsNullOrWhiteSpace(_almacenSesion.Token)
            || _almacenSesion.UsuarioActual is null)
        {
            MensajeError = "La sesión ya no está activa. Inicie sesión nuevamente.";
            ModoCambioPassword = false;
            return;
        }

        if (string.IsNullOrWhiteSpace(PasswordNueva)
            || PasswordNueva.Length < LongitudMinimaPassword)
        {
            MensajeError = $"La contraseña nueva debe tener al menos {LongitudMinimaPassword} caracteres.";
            return;
        }

        if (!string.Equals(PasswordNueva, ConfirmacionPassword, StringComparison.Ordinal))
        {
            MensajeError = "La confirmación no coincide con la contraseña nueva.";
            return;
        }

        if (string.Equals(PasswordNueva, _passwordTemporalActual, StringComparison.Ordinal))
        {
            MensajeError = "La contraseña nueva debe ser diferente a la actual.";
            return;
        }

        string nueva = PasswordNueva;
        LimpiarCamposPassword();

        EstaOcupado = true;
        NotificarCambio(nameof(TextoBotonPrincipal));
        try
        {
            await _cliente.CambiarPasswordAsync(
                    _almacenSesion.UrlServidor,
                    _almacenSesion.Token,
                    new CambiarPasswordRequest
                    {
                        PasswordActual = _passwordTemporalActual,
                        PasswordNueva = nueva
                    })
                .ConfigureAwait(true);

            _passwordTemporalActual = string.Empty;
            _almacenSesion.ActualizarUsuario(_almacenSesion.UsuarioActual with
            {
                DebeCambiarPassword = false
            });
            ModoCambioPassword = false;

            LoginCompletado?.Invoke(this, EventArgs.Empty);
        }
        catch (ApiClienteException ex)
        {
            MensajeError = ex.Message;
        }
        finally
        {
            nueva = string.Empty;
            EstaOcupado = false;
            NotificarCambio(nameof(TextoBotonPrincipal));
        }
    }

    public async Task CancelarCambioPasswordAsync()
    {
        MensajeError = null;
        EstaOcupado = true;
        try
        {
            if (_almacenSesion.EstaAutenticado
                && _almacenSesion.UrlServidor is not null
                && !string.IsNullOrWhiteSpace(_almacenSesion.Token))
            {
                try
                {
                    await _cliente.CerrarSesionAsync(
                            _almacenSesion.UrlServidor,
                            _almacenSesion.Token)
                        .ConfigureAwait(true);
                }
                catch (ApiClienteException)
                {
                    // Se limpia igualmente el estado local si el servidor no responde.
                }
            }
        }
        finally
        {
            _passwordTemporalActual = string.Empty;
            _almacenSesion.Limpiar();
            LimpiarCamposPassword();
            ModoCambioPassword = false;
            EstaOcupado = false;
        }
    }

    private void LimpiarCamposPassword()
    {
        Password = string.Empty;
        PasswordNueva = string.Empty;
        ConfirmacionPassword = string.Empty;
        LimpiarPasswordsSolicitado?.Invoke(this, EventArgs.Empty);
    }

    private void ActualizarComandos()
    {
        (IniciarSesionCommand as ComandoAsincrono)?.NotificarCambioEjecucion();
        (CambiarPasswordCommand as ComandoAsincrono)?.NotificarCambioEjecucion();
        (ProbarConexionCommand as ComandoAsincrono)?.NotificarCambioEjecucion();
        (CancelarCambioPasswordCommand as ComandoAsincrono)?.NotificarCambioEjecucion();
    }
}
