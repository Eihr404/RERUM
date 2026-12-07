namespace Rerum.Application.Trabajadores;

/// <summary>Casos de uso de trabajadores y de su catálogo de áreas de trabajo.</summary>
public interface ITrabajadoresService
{
    Task<IReadOnlyList<TrabajadorDetalle>> ListarAsync(
        FiltroTrabajadores filtro,
        CancellationToken cancellationToken = default);

    Task<TrabajadorDetalle> ObtenerAsync(
        int idTrabajador,
        CancellationToken cancellationToken = default);

    Task<TrabajadorDetalle> CrearAsync(
        GuardarTrabajador solicitud,
        CancellationToken cancellationToken = default);

    Task<TrabajadorDetalle> ActualizarAsync(
        int idTrabajador,
        GuardarTrabajador solicitud,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AreaTrabajoDetalle>> ListarAreasAsync(
        CancellationToken cancellationToken = default);

    Task<AreaTrabajoDetalle> ObtenerAreaAsync(
        int idArea,
        CancellationToken cancellationToken = default);

    Task<AreaTrabajoDetalle> CrearAreaAsync(
        string nombre,
        CancellationToken cancellationToken = default);

    Task<AreaTrabajoDetalle> RenombrarAreaAsync(
        int idArea,
        string nombre,
        CancellationToken cancellationToken = default);

    Task EliminarAreaAsync(
        int idArea,
        CancellationToken cancellationToken = default);
}
