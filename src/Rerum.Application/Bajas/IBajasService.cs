namespace Rerum.Application.Bajas;

public interface IBajasService
{
    Task<IReadOnlyList<BajaResultado>> ListarAsync(
        FiltroBajas filtro,
        CancellationToken cancellationToken = default);

    Task<BajaResultado> ObtenerAsync(
        int idBaja,
        CancellationToken cancellationToken = default);

    Task<BajaResultado> CrearAsync(
        SolicitudBaja solicitud,
        CancellationToken cancellationToken = default);
}
