using System.Collections.ObjectModel;
using System.Net.Http;
using System.Windows.Input;
using Rerum.Contracts.Indicadores;
using Rerum.Desktop.Comun;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.ViewModels;

internal sealed class DashboardViewModel : BaseViewModel, IDisposable
{
    private readonly ContextoModulo _contexto;
    private readonly ClienteIndicadoresApi _cliente;
    private readonly Action<string, string?> _navegar;
    private CancellationTokenSource? _activacion;
    private bool _ocupado;
    private bool _selectorOperacionVisible;
    private string _estado = "Los indicadores se cargar\u00E1n al abrir Inicio.";
    private InicioIndicadoresDto? _datos;
    private readonly ComandoVisual _comandoActualizar;

    public DashboardViewModel(ContextoModulo contexto, Action<string, string?> navegar)
    {
        _contexto = contexto;
        _cliente = new ClienteIndicadoresApi(contexto);
        _navegar = navegar;
        _comandoActualizar = new ComandoVisual(() => _ = CargarAsync(), () => !_ocupado);
        Actualizar = _comandoActualizar;
        NuevaCompra = new ComandoVisual(() => _navegar("Compras", null), () => PuedeComprar);
        Devolucion = new ComandoVisual(() => _navegar("Devoluciones", null), () => PuedeEscribir);
        MostrarSelectorOperacion = new ComandoVisual(() => SelectorOperacionVisible = !SelectorOperacionVisible,
            () => PuedeEscribir);
        NuevoPrestamo = new ComandoVisual(() => _navegar("Pr\u00E9stamos", null), () => PuedeEscribir);
        NuevaSalida = new ComandoVisual(() => _navegar("Movimientos", null), () => PuedeEscribir);
        VerAlertas = new ComandoVisual(() => _navegar("Alertas de stock", null));
        VerReportes = new ComandoVisual(() => _navegar("Reportes", null), () => EsAdministrador);
        VerPrestamosVencidos = new ComandoVisual(() => _navegar("Pr\u00E9stamos", "ATRASADO"));
        VerAprobaciones = new ComandoVisual(() => _navegar("Aprobaciones", null), () => PuedeGestionarAprobaciones);
    }

    public ICommand Actualizar { get; }
    public ICommand NuevaCompra { get; }
    public ICommand Devolucion { get; }
    public ICommand MostrarSelectorOperacion { get; }
    public ICommand NuevoPrestamo { get; }
    public ICommand NuevaSalida { get; }
    public ICommand VerAlertas { get; }
    public ICommand VerReportes { get; }
    public ICommand VerPrestamosVencidos { get; }
    public ICommand VerAprobaciones { get; }
    internal ContextoModulo Contexto => _contexto;

    public ObservableCollection<PuntoActividadDto> ActividadGrafico { get; } = [];
    public ObservableCollection<AlertaStockDto> AlertasStock { get; } = [];
    public ObservableCollection<ActividadRecienteDto> ActividadReciente { get; } = [];

    public bool PuedeComprar => PuedeEscribir && EsAdministrador;
    public bool PuedeEscribir => _contexto.Sesion.UsuarioActual is { Activo: true, SoloLectura: false };
    public bool EsAdministrador => _contexto.Sesion.UsuarioActual?.Rol == "r_admin";
    public bool EsAsistente => _contexto.Sesion.UsuarioActual?.Rol == "r_asistente";
    public bool PuedeGestionarAprobaciones => PuedeEscribir && EsAdministrador;
    public bool MostrarPendientesSinAccesoAprobaciones => EsAsistente;
    public bool MostrarPendientesSoloLectura => EsAdministrador && !PuedeGestionarAprobaciones;
    public bool SelectorOperacionVisible { get => _selectorOperacionVisible; private set => EstablecerPropiedad(ref _selectorOperacionVisible, value); }
    public bool Ocupado { get => _ocupado; private set => EstablecerPropiedad(ref _ocupado, value); }
    public string Estado { get => _estado; private set => EstablecerPropiedad(ref _estado, value); }
    public InicioIndicadoresDto? Datos { get => _datos; private set => EstablecerPropiedad(ref _datos, value); }
    public int ContadorAlertas => Datos is null ? 0 : Datos.ProductosBajoMinimo + Datos.PrestamosAtrasados
        + Datos.ProductosCaducados + Datos.ProductosPorCaducar + Datos.SolicitudesPendientes + Datos.InconsistenciasTalla;
    public bool HayNotificaciones => ContadorAlertas > 0;
    public bool TieneInconsistenciasVisibles => EsAdministrador && Datos?.InconsistenciasTalla > 0;
    public bool HayAlertas => AlertasStock.Count > 0;
    public bool SinAlertas => !HayAlertas;
    public bool HayActividad => ActividadReciente.Count > 0;
    public bool SinActividad => !HayActividad;
    public string PeriodoTexto => Datos is null ? "\u00DAltimos siete d\u00EDas" : $"{Datos.Desde:dd/MM} \u2013 {Datos.Hasta:dd/MM}";

    public async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (_ocupado || !_contexto.Sesion.EstaAutenticado)
        {
            return;
        }

        _activacion?.Cancel();
        _activacion?.Dispose();
        _activacion = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken ct = _activacion.Token;
        Ocupado = true;
        _comandoActualizar.Actualizar();
        Estado = "Consultando datos actuales\u2026";
        try
        {
            InicioIndicadoresDto respuesta = await _cliente.InicioAsync(null, null, ct).ConfigureAwait(true);
            ct.ThrowIfCancellationRequested();
            Datos = respuesta;
            ActividadGrafico.Clear();
            foreach (PuntoActividadDto punto in respuesta.Actividad)
            {
                ActividadGrafico.Add(punto);
            }

            AlertasStock.Clear();
            foreach (AlertaStockDto alerta in respuesta.AlertasStock)
            {
                AlertasStock.Add(alerta);
            }

            ActividadReciente.Clear();
            foreach (ActividadRecienteDto actividad in respuesta.ActividadReciente)
            {
                ActividadReciente.Add(actividad);
            }

            Estado = respuesta.TotalActivos == 0 && respuesta.ConsumiblesRegistrados == 0
                ? "No hay productos registrados para mostrar." : "Datos actuales del inventario y las operaciones autorizadas.";
            NotificarCambio(nameof(ContadorAlertas));
            NotificarCambio(nameof(HayNotificaciones));
            NotificarCambio(nameof(TieneInconsistenciasVisibles));
            NotificarCambio(nameof(HayAlertas));
            NotificarCambio(nameof(SinAlertas));
            NotificarCambio(nameof(HayActividad));
            NotificarCambio(nameof(SinActividad));
            NotificarCambio(nameof(PeriodoTexto));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // La vista se ocultó o la sesión terminó.
        }
        catch (Exception error) when (error is ApiClienteException or HttpRequestException or InvalidOperationException
            or System.Text.Json.JsonException)
        {
            Datos = null;
            ActividadGrafico.Clear();
            AlertasStock.Clear();
            ActividadReciente.Clear();
            Estado = "No se pudo actualizar Inicio: " + error.Message;
            NotificarCambio(nameof(ContadorAlertas));
            NotificarCambio(nameof(HayNotificaciones));
            NotificarCambio(nameof(TieneInconsistenciasVisibles));
            NotificarCambio(nameof(HayAlertas));
            NotificarCambio(nameof(SinAlertas));
            NotificarCambio(nameof(HayActividad));
            NotificarCambio(nameof(SinActividad));
        }
        finally
        {
            Ocupado = false;
            _comandoActualizar.Actualizar();
        }
    }

    public void CancelarCarga()
    {
        _activacion?.Cancel();
    }

    public void Dispose()
    {
        _activacion?.Cancel();
        _activacion?.Dispose();
        _activacion = null;
        GC.SuppressFinalize(this);
    }
}
