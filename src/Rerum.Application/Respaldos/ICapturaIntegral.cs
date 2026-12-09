namespace Rerum.Application.Respaldos;

public interface ICapturaIntegral
{
    Task GenerarAsync(string destino, CancellationToken cancellationToken);

    Task<ResultadoHerramienta> VerificarAsync(string ruta, CancellationToken cancellationToken);

    Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(string ruta, CancellationToken cancellationToken);
}
