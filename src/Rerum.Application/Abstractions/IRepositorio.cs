namespace Rerum.Application.Abstractions;

/// <summary>Operaciones comunes de un repositorio.</summary>
public interface IRepositorio<TEntidad, TClave>
    where TEntidad : class
{
    Task<TEntidad?> ObtenerPorIdAsync(TClave id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TEntidad>> ListarAsync(CancellationToken cancellationToken = default);

    Task AgregarAsync(TEntidad entidad, CancellationToken cancellationToken = default);

    void Actualizar(TEntidad entidad);

    void Eliminar(TEntidad entidad);

    IQueryable<TEntidad> Consultar();
}
