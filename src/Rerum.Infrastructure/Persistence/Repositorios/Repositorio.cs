using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;

namespace Rerum.Infrastructure.Persistence.Repositorios;

/// <summary>Implementación común de un repositorio sobre EF Core.</summary>
public class Repositorio<TEntidad, TClave> : IRepositorio<TEntidad, TClave>
    where TEntidad : class
{
    private readonly DbSet<TEntidad> _conjunto;

    protected Repositorio(RerumDbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        Contexto = contexto;
        _conjunto = contexto.Set<TEntidad>();
    }

    protected RerumDbContext Contexto { get; }

    protected virtual IQueryable<TEntidad> ConsultaPaginada => _conjunto.AsNoTracking();

    public virtual async Task<TEntidad?> ObtenerPorIdAsync(
        TClave id,
        CancellationToken cancellationToken = default)
    {
        object?[] clave = [id];
        return await _conjunto.FindAsync(clave, cancellationToken).ConfigureAwait(false);
    }

    public virtual async Task<IReadOnlyList<TEntidad>> ListarAsync(CancellationToken cancellationToken = default)
        => await _conjunto.ToListAsync(cancellationToken).ConfigureAwait(false);

    public virtual async Task AgregarAsync(TEntidad entidad, CancellationToken cancellationToken = default)
        => await _conjunto.AddAsync(entidad, cancellationToken).ConfigureAwait(false);

    public virtual void Actualizar(TEntidad entidad)
    {
        if (Contexto.Entry(entidad).State == EntityState.Detached)
        {
            _conjunto.Update(entidad);
        }
        // Para entidades rastreadas, EF Core detecta los cambios sin reescribir columnas intactas.
    }

    public virtual void Eliminar(TEntidad entidad) => _conjunto.Remove(entidad);

    public IQueryable<TEntidad> Consultar() => _conjunto.AsQueryable();

    public Task<bool> ExisteAsync(Expression<Func<TEntidad, bool>> filtro, CancellationToken cancellationToken)
        => _conjunto.AnyAsync(filtro, cancellationToken);

    public async Task<PaginaCatalogo<TEntidad>> BuscarPaginaAsync(Expression<Func<TEntidad, bool>> filtro,
        Func<IQueryable<TEntidad>, IOrderedQueryable<TEntidad>> ordenar, int pagina, int tamano,
        CancellationToken cancellationToken)
    {
        var consulta = ConsultaPaginada.Where(filtro);
        int total = await consulta.CountAsync(cancellationToken).ConfigureAwait(false);
        var elementos = await ordenar(consulta).Skip((pagina - 1) * tamano).Take(tamano)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(elementos, total);
    }
}
