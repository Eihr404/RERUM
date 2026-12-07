using System.Globalization;
using System.Windows.Input;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Comun;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Autenticacion.ViewModels;

/// <summary>ViewModel de la ventana principal y monitoreo de sesión activa.</summary>
public sealed class MainWindowViewModel : BaseViewModel, IDisposable
{
    private static readonly TimeZoneInfo ZonaLocal = ResolverZonaGuayaquil();

    private readonly IAlmacenSesion _almacen;
    private readonly IGestorSesionCliente _gestorSesion;
    private readonly TimeProvider _reloj;

    private bool _estaOcupado;
    private string _estadoSesionTexto = "Sesión activa verificada";
    private string _ultimaVerificacionTexto = "Al iniciar sesión";
    private string? _avisoConexion;
    private bool _finalizado;

    public MainWindowViewModel(
        IAlmacenSesion almacen,
        IGestorSesionCliente gestorSesion,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(almacen);
        ArgumentNullException.ThrowIfNull(gestorSesion);

        _almacen = almacen;
        _gestorSesion = gestorSesion;
        _reloj = reloj ?? TimeProvider.System;

        _gestorSesion.SesionFinalizada += OnSesionFinalizada;

        VerificarSesionCommand = new ComandoAsincrono(VerificarSesionAsync, () => !EstaOcupado && !_finalizado);
        CerrarSesionCommand = new ComandoAsincrono(CerrarSesionAsync, () => !EstaOcupado && !_finalizado);

        ActualizarTextoVerificacion(_reloj.GetUtcNow());
    }

    public event EventHandler<SesionFinalizadaEventArgs>? SesionFinalizada;

    public string NombreVisible
    {
        get
        {
            UsuarioDto? usuario = _almacen.UsuarioActual;
            if (usuario is null)
            {
                return string.Empty;
            }

            return string.IsNullOrWhiteSpace(usuario.Nombres)
                ? usuario.Usuario
                : usuario.Nombres;
        }
    }

    public string NombreUsuario => _almacen.UsuarioActual?.Usuario ?? string.Empty;

    public string RolVisible => _almacen.UsuarioActual?.Rol == "r_admin"
        ? "Administrador"
        : "Asistente";

    public bool EsPresidente => _almacen.UsuarioActual?.EsPresidente ?? false;

    public bool EsSoloLectura => _almacen.UsuarioActual?.SoloLectura ?? false;

    public bool PuedeEscribir => !EsSoloLectura;

    public bool PuedeGestionarUsuarios
        => _almacen.UsuarioActual?.Rol == "r_admin" && !EsSoloLectura;

    public string UrlServidorVisible => _almacen.UrlServidor?.ToString().TrimEnd('/') ?? string.Empty;

    public string ResumenSesion => string.IsNullOrWhiteSpace(NombreUsuario)
        ? "No hay una sesión activa."
        : $"Conectado al servidor {UrlServidorVisible} como {NombreUsuario}.";

    public string EstadoSesionTexto
    {
        get => _estadoSesionTexto;
        private set => EstablecerPropiedad(ref _estadoSesionTexto, value);
    }

    public string UltimaVerificacionTexto
    {
        get => _ultimaVerificacionTexto;
        private set => EstablecerPropiedad(ref _ultimaVerificacionTexto, value);
    }

    public string? AvisoConexion
    {
        get => _avisoConexion;
        private set
        {
            if (EstablecerPropiedad(ref _avisoConexion, value))
            {
                NotificarCambio(nameof(TieneAvisoConexion));
            }
        }
    }

    public bool TieneAvisoConexion => !string.IsNullOrWhiteSpace(AvisoConexion);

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

    public ICommand VerificarSesionCommand { get; }

    public ICommand CerrarSesionCommand { get; }

    public async Task VerificarSesionAsync()
    {
        if (EstaOcupado || _finalizado)
        {
            return;
        }

        EstaOcupado = true;
        AvisoConexion = null;
        EstadoSesionTexto = "Verificando sesión con el servidor...";

        try
        {
            EstadoVerificacionSesion estado = await _gestorSesion
                .VerificarSesionAsync()
                .ConfigureAwait(true);

            switch (estado)
            {
                case EstadoVerificacionSesion.Valida:
                    NotificarIdentidad();
                    EstadoSesionTexto = "Sesión activa verificada";
                    ActualizarTextoVerificacion(_reloj.GetUtcNow());
                    break;

                case EstadoVerificacionSesion.ErrorConexion:
                    EstadoSesionTexto = "Sin conexión temporal con el servidor";
                    AvisoConexion = "No se pudo validar la sesión con la API. Se reintentará automáticamente.";
                    break;

                case EstadoVerificacionSesion.Invalida:
                    EstadoSesionTexto = "Sesión finalizada";
                    break;
            }
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    public async Task CerrarSesionAsync()
    {
        if (EstaOcupado || _finalizado)
        {
            return;
        }

        EstaOcupado = true;
        EstadoSesionTexto = "Cerrando sesión...";

        try
        {
            await _gestorSesion.CerrarSesionAsync().ConfigureAwait(true);
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    public void Dispose()
        => _gestorSesion.SesionFinalizada -= OnSesionFinalizada;

    private void OnSesionFinalizada(object? sender, SesionFinalizadaEventArgs e)
    {
        _finalizado = true;
        NotificarIdentidad();
        ActualizarComandos();
        SesionFinalizada?.Invoke(this, e);
    }

    private void NotificarIdentidad()
    {
        NotificarCambio(nameof(NombreVisible));
        NotificarCambio(nameof(NombreUsuario));
        NotificarCambio(nameof(RolVisible));
        NotificarCambio(nameof(EsPresidente));
        NotificarCambio(nameof(EsSoloLectura));
        NotificarCambio(nameof(PuedeEscribir));
        NotificarCambio(nameof(UrlServidorVisible));
        NotificarCambio(nameof(ResumenSesion));
    }

    private void ActualizarTextoVerificacion(DateTimeOffset utc)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(utc, ZonaLocal);
        UltimaVerificacionTexto = local.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
    }

    private void ActualizarComandos()
    {
        (VerificarSesionCommand as ComandoAsincrono)?.NotificarCambioEjecucion();
        (CerrarSesionCommand as ComandoAsincrono)?.NotificarCambioEjecucion();
    }

    private static TimeZoneInfo ResolverZonaGuayaquil()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Guayaquil");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone(
                    "America/Guayaquil",
                    TimeSpan.FromHours(-5),
                    "Hora de Ecuador",
                    "Hora de Ecuador");
            }
        }
    }
}
