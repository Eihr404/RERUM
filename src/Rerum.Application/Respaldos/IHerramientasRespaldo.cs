namespace Rerum.Application.Respaldos;

public interface IHerramientasRespaldo
{
    Task<ResultadoHerramienta> GenerarAsync(string rutaArchivo, CancellationToken cancellationToken);

    Task<ResultadoHerramienta> VerificarAsync(string rutaArchivo, CancellationToken cancellationToken);

    Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(string rutaArchivo, CancellationToken cancellationToken);

    Task<ResultadoHerramienta> RestaurarSobreVigenteAsync(
        string rutaArchivo,
        IReadOnlyList<RegistroRespaldo> registrosAConservar,
        CancellationToken cancellationToken);
}
