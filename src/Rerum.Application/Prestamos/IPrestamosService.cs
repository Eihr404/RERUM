namespace Rerum.Application.Prestamos;

public interface IPrestamosService
{
    Task<IReadOnlyList<PrestamoResultado>> ListarAsync(
        FiltroPrestamos filtro,
        CancellationToken cancellationToken = default);

    Task<PrestamoResultado> ObtenerAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default);

    Task<PrestamoResultado> CrearAsync(
        SolicitudPrestamo solicitud,
        CancellationToken cancellationToken = default);

    Task<PrestamoResultado> DevolverAsync(
        int idPrestamo,
        DateTimeOffset? fechaHoraDevolucion,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentoResultado>> ListarDocumentosAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default);

    Task<DocumentoResultado> AgregarDocumentoAsync(
        int idPrestamo,
        SolicitudDocumentoPrestamo solicitud,
        CancellationToken cancellationToken = default);

    Task<DocumentoResultado> ActualizarDocumentoAsync(
        int idPrestamo,
        int idDocumento,
        SolicitudDocumentoPrestamo solicitud,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentoResultado>> VerificarDocumentosAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default);

    Task<string> ObtenerHoraLimiteAsync(CancellationToken cancellationToken = default);

    Task<string> CambiarHoraLimiteAsync(
        string hora,
        CancellationToken cancellationToken = default);
}
