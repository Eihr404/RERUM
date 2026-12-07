using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Repositorios;

/// <summary>Repositorio de productos.</summary>
public sealed class ProductoRepositorio : Repositorio<Producto, string>, IProductoRepositorio
{
    private const int TamanoPaginaMaximo = 200;

    public ProductoRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<(IReadOnlyList<Producto> Elementos, int Total)> BuscarAsync(
        string? buscar,
        int? idCategoria,
        TipoProducto? tipo,
        EstadoProducto? estado,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Producto> consulta = Consultar();

        if (!string.IsNullOrWhiteSpace(buscar))
        {
            string patron = $"%{buscar.Trim()}%";
            consulta = consulta.Where(producto =>
                EF.Functions.ILike(producto.Nombre, patron)
                || EF.Functions.ILike(producto.CodigoBarras, patron));
        }

        if (idCategoria is > 0)
        {
            consulta = consulta.Where(producto => producto.IdCategoria == idCategoria);
        }

        if (tipo is not null)
        {
            TipoProducto valorTipo = tipo.Value;
            consulta = consulta.Where(producto => producto.Tipo == valorTipo);
        }

        if (estado is not null)
        {
            EstadoProducto valorEstado = estado.Value;
            consulta = consulta.Where(producto => producto.Estado == valorEstado);
        }

        int total = await consulta.CountAsync(cancellationToken).ConfigureAwait(false);
        int paginaNormalizada = Math.Max(pagina, 1);
        int tamanoNormalizado = Math.Clamp(tamanoPagina, 1, TamanoPaginaMaximo);

        List<Producto> elementos = await consulta
            .OrderBy(producto => producto.Nombre)
            .ThenBy(producto => producto.CodigoBarras)
            .Skip((paginaNormalizada - 1) * tamanoNormalizado)
            .Take(tamanoNormalizado)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (elementos, total);
    }

    public async Task<bool> ExisteAsync(
        string codigoBarras,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoBarras);

        return await Consultar()
            .AnyAsync(producto => producto.CodigoBarras == codigoBarras, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> TieneRelacionesAsync(
        string codigoBarras,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoBarras);

        return await Contexto.DetallesCompra
                .AnyAsync(detalle => detalle.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false)
            || await Contexto.DetallesMovimiento
                .AnyAsync(detalle => detalle.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false)
            || await Contexto.DetallesPrestamo
                .AnyAsync(detalle => detalle.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false)
            || await Contexto.Bajas
                .AnyAsync(baja => baja.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false)
            || await Contexto.CodigosProveedorProducto
                .AnyAsync(codigo => codigo.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false)
            || await Contexto.FechasProducto
                .AnyAsync(fecha => fecha.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false)
            || await Contexto.MedidasProducto
                .AnyAsync(medida => medida.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false)
            || await Contexto.TallasProducto
                .AnyAsync(talla => talla.CodigoBarras == codigoBarras, cancellationToken)
                .ConfigureAwait(false);
    }
}

/// <summary>Repositorio de categorías de área.</summary>
public sealed class CategoriaAreaRepositorio : Repositorio<CategoriaArea, int>, ICategoriaAreaRepositorio
{
    public CategoriaAreaRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public Task<int> EditarCatalogoAsync(int id, string nombre, string prefijo, CancellationToken ct)
        => Consultar().Where(item => item.Id == id).ExecuteUpdateAsync(cambio => cambio.SetProperty(item => item.NombreArea, nombre).SetProperty(item => item.CodigoPrefijo, prefijo), ct);

    public async Task<bool> ExisteAsync(
        string nombreArea,
        string codigoPrefijo,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreArea);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoPrefijo);

        return await Consultar()
            .AnyAsync(
                categoria => categoria.NombreArea == nombreArea
                    && categoria.CodigoPrefijo == codigoPrefijo,
                cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>Repositorio de proveedores.</summary>
public sealed class ProveedorRepositorio : Repositorio<Proveedor, int>, IProveedorRepositorio
{
    public ProveedorRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<bool> ExisteCodigoAsync(
        string codigo,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        return await Consultar()
            .AnyAsync(proveedor => proveedor.Codigo == codigo, cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>Repositorio de trabajadores.</summary>
public sealed class TrabajadorRepositorio : Repositorio<Trabajador, int>, ITrabajadorRepositorio
{
    public TrabajadorRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<bool> ExisteIdentificacionAsync(
        string identificacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identificacion);

        return await Consultar()
            .AnyAsync(trabajador => trabajador.Identificacion == identificacion, cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>Repositorio de medidas.</summary>
public sealed class MedidaRepositorio : Repositorio<Medida, int>, IMedidaRepositorio
{
    public MedidaRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public Task<int> EditarCatalogoAsync(int id, string nombre, CancellationToken ct)
        => Consultar().Where(item => item.Id == id).ExecuteUpdateAsync(cambio => cambio.SetProperty(item => item.Nombre, nombre), ct);
}

/// <summary>Repositorio de tallas.</summary>
public sealed class TallaRepositorio : Repositorio<Talla, int>, ITallaRepositorio
{
    public TallaRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public Task<int> EditarCatalogoAsync(int id, string nombre, CancellationToken ct)
        => Consultar().Where(item => item.Id == id).ExecuteUpdateAsync(cambio => cambio.SetProperty(item => item.Nombre, nombre), ct);
}

/// <summary>Repositorio de áreas de proveedor.</summary>
public sealed class AreaProveedorRepositorio : Repositorio<AreaProveedor, int>, IAreaProveedorRepositorio
{
    public AreaProveedorRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }
}

/// <summary>Repositorio de áreas de trabajo.</summary>
public sealed class AreaTrabajoRepositorio : Repositorio<AreaTrabajo, int>, IAreaTrabajoRepositorio
{
    public AreaTrabajoRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }
}
