using System.Linq.Expressions;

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

    Task<bool> ExisteAsync(Expression<Func<TEntidad, bool>> filtro, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Consultar().Any(filtro));
    }

    Task<PaginaCatalogo<TEntidad>> BuscarPaginaAsync(Expression<Func<TEntidad, bool>> filtro,
        Func<IQueryable<TEntidad>, IOrderedQueryable<TEntidad>> ordenar, int pagina, int tamano,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var consulta = Consultar().Where(filtro);
        return Task.FromResult(new PaginaCatalogo<TEntidad>(
            ordenar(consulta).Skip((pagina - 1) * tamano).Take(tamano).ToArray(), consulta.Count()));
    }
}

public sealed record PaginaCatalogo<T>(IReadOnlyList<T> Elementos, int Total);
