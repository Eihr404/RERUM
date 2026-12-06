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

    public virtual void Actualizar(TEntidad entidad) => _conjunto.Update(entidad);

    public virtual void Eliminar(TEntidad entidad) => _conjunto.Remove(entidad);

    public IQueryable<TEntidad> Consultar() => _conjunto.AsQueryable();
}
