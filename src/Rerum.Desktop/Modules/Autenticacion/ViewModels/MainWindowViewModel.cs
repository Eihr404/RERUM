using System.Globalization;
using System.IO;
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
    private readonly CancellationTokenSource _operaciones = new();

    private bool _estaOcupado;
    private bool _cerrandoSesion;
    private bool _cambiandoServidor;
    private SesionFinalizadaEventArgs? _salidaCambioServidor;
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

        VerificarSesionCommand = new ComandoAsincrono(VerificarSesionAsync, () => !EstaOcupado && !_cerrandoSesion && !_finalizado);
        CerrarSesionCommand = new ComandoAsincrono(CerrarSesionAsync, () => !_cerrandoSesion && !_finalizado);

        ActualizarTextoVerificacion(_reloj.GetUtcNow());
    }

    public event EventHandler<SesionFinalizadaEventArgs>? SesionFinalizada;

    /// <summary>Almacén en memoria usado por las vistas que llaman a la API autenticada.</summary>
    public IAlmacenSesion AlmacenSesion => _almacen;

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

    public bool EsAdministrador => _almacen.UsuarioActual?.Rol == "r_admin";

    public string RolVisible => EsAdministrador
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

    internal bool PuedeConfigurarServidor => !_cambiandoServidor && !_cerrandoSesion && !_finalizado;

    internal async Task CambiarServidorAsync(Func<Task> guardar)
    {
        if (!PuedeConfigurarServidor)
        {
            throw new OperationCanceledException();
        }

        _cambiandoServidor = true;
        bool guardado = false;
        try
        {
            await CerrarSesionAsync();
            await guardar();
            guardado = true;
        }
        finally
        {
            _cambiandoServidor = false;
            if (_salidaCambioServidor is { } salida)
            {
                _salidaCambioServidor = null;
                string aviso = guardado
                    ? "El servidor cambió. Inicia sesión nuevamente."
                    : "No se pudo guardar el servidor. Inicia sesión nuevamente en el destino anterior.";
                SesionFinalizada?.Invoke(this, new SesionFinalizadaEventArgs(
                    salida.Motivo, salida.Mensaje is null ? aviso : $"{aviso} {salida.Mensaje}"));
            }
        }
    }

    public async Task VerificarSesionAsync()
    {
        if (EstaOcupado || _cerrandoSesion || _finalizado)
        {
            return;
        }

        EstaOcupado = true;
        AvisoConexion = null;
        EstadoSesionTexto = "Verificando sesión con el servidor...";

        try
        {
            EstadoVerificacionSesion estado = await _gestorSesion
                .VerificarSesionAsync(_operaciones.Token)
                .ConfigureAwait(true);

            if (_cerrandoSesion || _finalizado)
            {
                return;
            }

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
        catch (OperationCanceledException) when (_cerrandoSesion || _finalizado)
        {
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    public async Task CerrarSesionAsync()
    {
        if (_cerrandoSesion || _finalizado)
        {
            return;
        }

        _cerrandoSesion = true;
        ActualizarComandos();
        _operaciones.Cancel();
        EstadoSesionTexto = "Cerrando sesión...";

        try
        {
            await _gestorSesion.CerrarSesionAsync().ConfigureAwait(true);
        }
        finally
        {
            _cerrandoSesion = false;
            ActualizarComandos();
        }
    }

    public void Dispose()
    {
        _gestorSesion.SesionFinalizada -= OnSesionFinalizada;
        _finalizado = true;
        _operaciones.Cancel();
        _operaciones.Dispose();
    }

    private void OnSesionFinalizada(object? sender, SesionFinalizadaEventArgs e)
    {
        if (_finalizado)
        {
            return;
        }

        _finalizado = true;
        _operaciones.Cancel();
        NotificarIdentidad();
        ActualizarComandos();
        if (_cambiandoServidor)
        {
            _salidaCambioServidor = e;
        }
        else
        {
            SesionFinalizada?.Invoke(this, e);
        }
    }

    private void NotificarIdentidad()
    {
        NotificarCambio(nameof(NombreVisible));
        NotificarCambio(nameof(NombreUsuario));
        NotificarCambio(nameof(RolVisible));
        NotificarCambio(nameof(EsAdministrador));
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
