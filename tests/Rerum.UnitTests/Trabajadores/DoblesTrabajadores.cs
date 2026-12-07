using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;

namespace Rerum.UnitTests.Trabajadores;

internal sealed class TrabajadorRepositorioFalso : ITrabajadorRepositorio
{
    private readonly List<Trabajador> _elementos = [];

    public IReadOnlyList<Trabajador> Elementos => _elementos;

    public void Sembrar(Trabajador trabajador) => _elementos.Add(trabajador);

    public Task<Trabajador?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(_elementos.FirstOrDefault(trabajador => trabajador.Id == id));

    public Task<IReadOnlyList<Trabajador>> ListarAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Trabajador>>(_elementos.ToArray());

    public Task AgregarAsync(Trabajador entidad, CancellationToken cancellationToken = default)
    {
        if (entidad.Id == 0)
        {
            entidad.Id = _elementos.Count == 0 ? 1 : _elementos.Max(trabajador => trabajador.Id) + 1;
        }

        _elementos.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(Trabajador entidad)
    {
    }

    public void Eliminar(Trabajador entidad) => _elementos.Remove(entidad);

    public IQueryable<Trabajador> Consultar() => _elementos.AsQueryable();

    public Task<bool> ExisteIdentificacionAsync(
        string identificacion,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_elementos.Any(trabajador => trabajador.Identificacion == identificacion));
}

internal sealed class AreaTrabajoRepositorioFalso : IAreaTrabajoRepositorio
{
    private readonly List<AreaTrabajo> _elementos = [];

    public IReadOnlyList<AreaTrabajo> Elementos => _elementos;

    public void Sembrar(AreaTrabajo area) => _elementos.Add(area);

    public Task<AreaTrabajo?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(_elementos.FirstOrDefault(area => area.Id == id));

    public Task<IReadOnlyList<AreaTrabajo>> ListarAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<AreaTrabajo>>(_elementos.ToArray());

    public Task AgregarAsync(AreaTrabajo entidad, CancellationToken cancellationToken = default)
    {
        if (entidad.Id == 0)
        {
            entidad.Id = _elementos.Count == 0 ? 1 : _elementos.Max(area => area.Id) + 1;
        }

        _elementos.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(AreaTrabajo entidad)
    {
    }

    public void Eliminar(AreaTrabajo entidad) => _elementos.Remove(entidad);

    public IQueryable<AreaTrabajo> Consultar() => _elementos.AsQueryable();
}
