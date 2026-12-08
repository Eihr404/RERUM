using Rerum.Contracts.Catalogos;

namespace Rerum.Desktop.Modules.Trabajadores.Services;

public interface IClienteTrabajadoresApi
{
    Task<IReadOnlyList<TrabajadorDto>> ListarAsync(
        Uri urlServidor,
        string token,
        string? buscar,
        int? idAreaTrabajo,
        bool? activo,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AreaTrabajoDto>> ListarAreasAsync(
        Uri urlServidor,
        string token,
        CancellationToken cancellationToken = default);

    Task<TrabajadorDto> CrearAsync(
        Uri urlServidor,
        string token,
        GuardarTrabajadorRequest solicitud,
        CancellationToken cancellationToken = default);

    Task<TrabajadorDto> ActualizarAsync(
        Uri urlServidor,
        string token,
        int idTrabajador,
        GuardarTrabajadorRequest solicitud,
        CancellationToken cancellationToken = default);
}
