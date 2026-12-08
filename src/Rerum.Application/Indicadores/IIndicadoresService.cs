namespace Rerum.Application.Indicadores;

/// <summary>Consulta indicadores de inventario, actividad administrativa, préstamos y bajas.</summary>
public interface IIndicadoresService
{
    Task<IndicadoresResumen> ObtenerResumenAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);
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
