namespace Rerum.Contracts.Indicadores;

/// <summary>Indicadores operativos agregados para un período local inclusivo.</summary>
public sealed record IndicadoresResumenDto(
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

public sealed record PuntoActividadDto(DateOnly Fecha, int Prestamos, int Devoluciones);
public sealed record AlertaStockDto(string Codigo, string Nombre, decimal Actual, decimal Minimo, string Unidad,
    string Estado, string? Imagen, int IdCategoria, string Categoria);
public sealed record AlertaCaducidadDto(string Codigo, string Nombre, DateOnly Caducidad, string Estado);
public sealed record DiferenciaInventarioDto(string Codigo, string Nombre, decimal StockGeneral, decimal SumaTallas, decimal Diferencia);
public sealed record ActividadRecienteDto(string Tipo, string Descripcion, DateTimeOffset Fecha, string Responsable);
public sealed record InicioIndicadoresDto(DateOnly Desde, DateOnly Hasta, int ActivosDisponibles, int ActivosPrestados,
    int ActivosNoDisponibles, int TotalActivos, int ConsumiblesRegistrados, int ProductosBajoMinimo,
    int ProductosAgotados, int PrestamosAtrasados, int ProductosCaducados, int ProductosPorCaducar,
    int SolicitudesPendientes, int InconsistenciasTalla, IReadOnlyList<PuntoActividadDto> Actividad,
    IReadOnlyList<AlertaStockDto> AlertasStock, IReadOnlyList<ActividadRecienteDto> ActividadReciente,
    IReadOnlyList<AlertaCaducidadDto> AlertasCaducidad, IReadOnlyList<DiferenciaInventarioDto> DiferenciasInventario);
public sealed record ValorIndicadorDto(string Etiqueta, decimal Valor, string? Unidad = null, int? Conteo = null);
public sealed record ReportesIndicadoresDto(DateOnly Desde, DateOnly Hasta,
    IReadOnlyList<ValorIndicadorDto> Inventario,
    IReadOnlyList<ValorIndicadorDto> InventarioPorCategoria,
    IReadOnlyList<ValorIndicadorDto> ConsumoPorProducto,
    IReadOnlyList<ValorIndicadorDto> ConsumoPorTrabajador,
    IReadOnlyList<ValorIndicadorDto> ConsumoPorAreaActual,
    IReadOnlyList<ValorIndicadorDto> ComprasPorProveedor,
    IReadOnlyList<ValorIndicadorDto> ComprasPorPeriodo,
    IReadOnlyList<ValorIndicadorDto> PrestamosPorPeriodo,
    IReadOnlyList<ValorIndicadorDto> DevolucionesPorPeriodo,
    IReadOnlyList<ValorIndicadorDto> BajasPorTipo);
