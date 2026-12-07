namespace Rerum.Application.Respaldos;

public interface IRespaldosService
{
    Task<IReadOnlyList<RespaldoResultado>> ListarAsync(CancellationToken cancellationToken = default);

    Task<RespaldoResultado> GenerarAsync(CancellationToken cancellationToken = default);

    Task<VerificacionRespaldoResultado> VerificarAsync(
        int idRespaldo,
        CancellationToken cancellationToken = default);

    Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(
        int idRespaldo,
        CancellationToken cancellationToken = default);

    Task<RestauracionVigenteResultado> RestaurarSobreVigenteAsync(
        int idRespaldo,
        string? confirmacion,
        CancellationToken cancellationToken = default);
}
