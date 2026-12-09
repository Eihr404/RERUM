namespace Rerum.Application.Indicadores;

/// <summary>Consulta indicadores de inventario, actividad administrativa, préstamos y bajas.</summary>
public interface IIndicadoresService
{
    Task<IndicadoresResumen> ObtenerResumenAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);

    Task<InicioIndicadores> ObtenerInicioAsync(DateOnly desde, DateOnly hasta, int idUsuario, bool administrador,
        int? limiteAlertas = 8, CancellationToken cancellationToken = default);

    Task<ReportesIndicadores> ObtenerReportesAsync(DateOnly desde, DateOnly hasta,
        CancellationToken cancellationToken = default);
}

public sealed record IndicadoresResumen(
    DateOnly Desde,
    DateOnly Hasta,
    int ProductosActivos,
    int ProductosBajoMinimo,
    int UsuariosActivos,
    int TrabajadoresActivos,
    int PrestamosEnPeriodo,
    int PrestamosAprobadosEnPeriodo,
    int DevolucionesEnPeriodo,
    int PrestamosPendientes,
    int PrestamosAtrasados,
    int BajasEnPeriodo,
    int BajasFisicas,
    int BajasLogicas,
    int BajasPendientes);

public sealed record PuntoActividad(DateOnly Fecha, int Prestamos, int Devoluciones);
public sealed record AlertaStock(string Codigo, string Nombre, decimal Actual, decimal Minimo, string Unidad,
    string Estado, string? Imagen, int IdCategoria, string Categoria);
public sealed record AlertaCaducidad(string Codigo, string Nombre, DateOnly Caducidad, string Estado);
public sealed record DiferenciaInventario(string Codigo, string Nombre, decimal StockGeneral, decimal SumaTallas, decimal Diferencia);
public sealed record ActividadReciente(string Tipo, string Descripcion, DateTimeOffset Fecha, string Responsable);
public sealed record InicioIndicadores(DateOnly Desde, DateOnly Hasta, int ActivosDisponibles, int ActivosPrestados,
    int ActivosNoDisponibles, int TotalActivos, int ConsumiblesRegistrados, int ProductosBajoMinimo,
    int ProductosAgotados, int PrestamosAtrasados, int ProductosCaducados, int ProductosPorCaducar,
    int SolicitudesPendientes, int InconsistenciasTalla, IReadOnlyList<PuntoActividad> Actividad,
    IReadOnlyList<AlertaStock> AlertasStock, IReadOnlyList<ActividadReciente> ActividadReciente,
    IReadOnlyList<AlertaCaducidad> AlertasCaducidad, IReadOnlyList<DiferenciaInventario> DiferenciasInventario);

public sealed record ValorIndicador(string Etiqueta, decimal Valor, string? Unidad = null, int? Conteo = null);
public sealed record ReportesIndicadores(DateOnly Desde, DateOnly Hasta,
    IReadOnlyList<ValorIndicador> Inventario,
    IReadOnlyList<ValorIndicador> InventarioPorCategoria,
    IReadOnlyList<ValorIndicador> ConsumoPorProducto,
    IReadOnlyList<ValorIndicador> ConsumoPorTrabajador,
    IReadOnlyList<ValorIndicador> ConsumoPorAreaActual,
    IReadOnlyList<ValorIndicador> ComprasPorProveedor,
    IReadOnlyList<ValorIndicador> ComprasPorPeriodo,
    IReadOnlyList<ValorIndicador> PrestamosPorPeriodo,
    IReadOnlyList<ValorIndicador> DevolucionesPorPeriodo,
    IReadOnlyList<ValorIndicador> BajasPorTipo);
