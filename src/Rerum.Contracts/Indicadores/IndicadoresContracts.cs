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
