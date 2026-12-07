namespace Rerum.Application.Importaciones;

public interface IImportacionService
{
    Task<ResultadoImportacion> PrevisualizarAsync(
        Stream archivo,
        string nombreArchivo,
        CancellationToken cancellationToken = default);

    Task<ResultadoImportacion> ConfirmarAsync(
        Stream archivo,
        string nombreArchivo,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ResultadoImportacion>> HistorialAsync(CancellationToken cancellationToken = default);
}
