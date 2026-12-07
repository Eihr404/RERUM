using System.ComponentModel;
using System.IO;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.ViewModels;

internal sealed class ConexionViewModel : INotifyPropertyChanged
{
    private readonly AlmacenConfiguracionServidor _almacen;
    private readonly ComprobadorConexion _comprobador;
    private CancellationTokenSource? _verificacion;
    private EstadoConexion _estado;
    private CancellationTokenSource? _destino;

    public ConexionViewModel(AlmacenConfiguracionServidor almacen, ComprobadorConexion comprobador)
    {
        _almacen = almacen;
        _comprobador = comprobador;
        VolverAComprobar = new ComandoVisual(() => _ = VerificarActualAsync(),
            () => Configuracion is not null && _estado != EstadoConexion.Comprobando);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? DestinoCambiado;

    public CancellationToken ObtenerTokenDestino(Uri destino)
        => Configuracion?.DireccionBase == destino
            ? (_destino ??= new CancellationTokenSource()).Token
            : new CancellationToken(canceled: true);

    public ConfiguracionServidor? Configuracion { get; private set; }

    public string Resumen => Describir(_estado, Configuracion);

    public bool Disponible => _estado == EstadoConexion.Disponible;

    public bool IdentidadNoConfiable => _estado == EstadoConexion.IdentidadNoConfiable;

    public ComandoVisual VolverAComprobar { get; }

    public async Task InicializarAsync()
    {
        try
        {
            Configuracion = await _almacen.CargarAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            CambiarEstado(EstadoConexion.ConfiguracionInvalida);
        }
    }

    public async Task GuardarAsync(ConfiguracionServidor configuracion, CancellationToken cancellationToken)
    {
        await _almacen.GuardarAsync(configuracion, cancellationToken);
        if (Configuracion?.DireccionBase != configuracion.DireccionBase)
        {
            Configuracion = configuracion;
            CancelarOperacionesDestino();
            DestinoCambiado?.Invoke(this, EventArgs.Empty);
        }

        _ = VerificarActualAsync();
    }

    public Task<EstadoConexion> ProbarAsync(ConfiguracionServidor configuracion, CancellationToken cancellationToken)
        => _comprobador.ProbarAsync(configuracion, cancellationToken);

    public async Task VerificarActualAsync()
    {
        if (Configuracion is not { } configuracion)
        {
            return;
        }

        _verificacion?.Cancel();
        using var actual = new CancellationTokenSource();
        _verificacion = actual;
        CambiarEstado(EstadoConexion.Comprobando);
        try
        {
            EstadoConexion estado = await ProbarAsync(configuracion, actual.Token);
            if (_verificacion == actual && !actual.IsCancellationRequested)
            {
                CambiarEstado(estado);
            }
        }
        catch (OperationCanceledException) when (actual.IsCancellationRequested)
        {
            // Una comprobación nueva o el cierre reemplazó este resultado.
        }
        finally
        {
            if (_verificacion == actual)
            {
                _verificacion = null;
            }
        }
    }

    public void Cancelar()
    {
        _verificacion?.Cancel();
        CancelarOperacionesDestino();
    }

    public void CancelarOperacionesDestino()
    {
        _destino?.Cancel();
        _destino?.Dispose();
        _destino = null;
    }

    public static string Describir(EstadoConexion estado, ConfiguracionServidor? configuracion)
    {
        string descripcion = estado switch
        {
            EstadoConexion.NoConfigurado => "Servidor no configurado",
            EstadoConexion.Comprobando => "Comprobando conexión…",
            EstadoConexion.Inaccesible => "Servidor inaccesible",
            EstadoConexion.SoloApi => "API disponible · PostgreSQL no disponible",
            EstadoConexion.Disponible => "API y PostgreSQL disponibles",
            EstadoConexion.ConfiguracionInvalida => "Error en la configuración del servidor",
            EstadoConexion.IdentidadNoConfiable => "Identidad del servidor no confiable",
            EstadoConexion.RespuestaInvalida => "Respuesta de salud inválida",
            EstadoConexion.TiempoAgotado => "Tiempo de espera agotado",
            _ => "Estado de conexión no disponible"
        };

        return (estado is EstadoConexion.Disponible or EstadoConexion.SoloApi)
            && configuracion?.DireccionBase.Scheme == Uri.UriSchemeHttp
            ? $"{descripcion} · HTTP de desarrollo"
            : descripcion;
    }

    private void CambiarEstado(EstadoConexion estado)
    {
        _estado = estado;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Resumen)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Disponible)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IdentidadNoConfiable)));
        VolverAComprobar.Actualizar();
    }
}
