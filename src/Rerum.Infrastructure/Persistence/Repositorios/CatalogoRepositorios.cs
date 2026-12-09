using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Application.Compras;
using Rerum.Application.Productos;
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
        EstadoOperativoProducto? estadoOperativo = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Producto> consulta = Consultar().AsNoTracking().Include(producto => producto.Categoria);

        if (!string.IsNullOrWhiteSpace(buscar))
        {
            string patron = "%" + buscar.Trim().Replace(@"\", @"\\", StringComparison.Ordinal).Replace("%", @"\%", StringComparison.Ordinal).Replace("_", @"\_", StringComparison.Ordinal) + "%";
            consulta = consulta.Where(producto =>
                EF.Functions.ILike(producto.Nombre, patron)
                || EF.Functions.ILike(producto.CodigoBarras, patron)
                || Contexto.CodigosProveedorProducto.Any(alterno => alterno.CodigoBarras == producto.CodigoBarras
                    && EF.Functions.ILike(alterno.CodigoProveedor, patron)));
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

        if (estadoOperativo is { } condicion)
        {
            consulta = consulta.Where(producto => producto.EstadoOperativo == condicion);
        }

        int total = await consulta.CountAsync(cancellationToken).ConfigureAwait(false);
        int tamanoNormalizado = Math.Clamp(tamanoPagina, 1, TamanoPaginaMaximo);
        int paginaNormalizada = Math.Clamp(pagina, 1, int.MaxValue / tamanoNormalizado);

        List<Producto> elementos = await consulta
            .OrderBy(producto => producto.Nombre)
            .ThenBy(producto => producto.CodigoBarras)
            .Skip((paginaNormalizada - 1) * tamanoNormalizado)
            .Take(tamanoNormalizado)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (elementos, total);
    }

    public void ActualizarEstado(Producto producto)
        => Contexto.Entry(producto).Property(item => item.Estado).IsModified = true;

    public async Task AplicarSaldoTallaAsync(string codigo, int idTalla, int cantidad, CancellationToken ct)
    {
        var vigente = await Contexto.TallasProducto.FindAsync([idTalla, codigo], ct).ConfigureAwait(false);
        if (cantidad == 0)
        {
            if (vigente is not null)
            {
                Contexto.TallasProducto.Remove(vigente);
            }

            return;
        }

        if (vigente is null)
        {
            await Contexto.TallasProducto.AddAsync(new()
            {
                IdTalla = idTalla,
                CodigoBarras = codigo,
                CantidadTalla = cantidad
            }, ct).ConfigureAwait(false);
        }
        else
        {
            vigente.CantidadTalla = cantidad;
        }
    }

    public async Task RegistrarDatosAdquisicionAsync(Producto producto, DateOnly fecha, string? codigoAlternativo,
        int? medida, IReadOnlyList<CantidadPorTalla> tallas, CancellationToken ct)
    {
        await Contexto.FechasProducto.AddAsync(new() { Producto = producto, Adquisicion = fecha }, ct).ConfigureAwait(false);
        if (codigoAlternativo is not null)
        {
            await Contexto.CodigosProveedorProducto.AddAsync(new()
            { Producto = producto, CodigoProveedor = codigoAlternativo }, ct).ConfigureAwait(false);
        }

        if (medida is int idMedida)
        {
            await Contexto.MedidasProducto.AddAsync(new()
            { Producto = producto, IdMedida = idMedida }, ct).ConfigureAwait(false);
        }

        foreach (var talla in tallas)
        {
            await Contexto.TallasProducto.AddAsync(new()
            { Producto = producto, IdTalla = talla.IdTalla, CantidadTalla = talla.Cantidad }, ct).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<string>> ListarCodigosAlternosAsync(CancellationToken ct)
        => await Contexto.CodigosProveedorProducto.Select(item => item.CodigoProveedor)
            .Distinct().ToListAsync(ct).ConfigureAwait(false);

    public Task<bool> CodigoEsAmbiguoAsync(string codigo, CancellationToken ct)
        => Contexto.CodigosProveedorProducto.AnyAsync(item => item.CodigoProveedor == codigo && item.CodigoBarras != codigo
            && Contexto.Productos.Any(producto => producto.CodigoBarras == codigo), ct);

    public async Task<DetalleProducto?> ObtenerDetalleAsync(string codigo, CancellationToken ct)
    {
        var consulta = Consultar().AsNoTracking().Include(item => item.Categoria);
        Producto? producto = await consulta.SingleOrDefaultAsync(item => item.CodigoBarras == codigo, ct).ConfigureAwait(false)
            ?? await consulta.SingleOrDefaultAsync(item => Contexto.CodigosProveedorProducto.Any(alterno =>
                alterno.CodigoProveedor == codigo && alterno.CodigoBarras == item.CodigoBarras), ct).ConfigureAwait(false);
        if (producto is null)
        {
            return null;
        }

        string clave = producto.CodigoBarras;
        var codigos = await Contexto.CodigosProveedorProducto.Where(item => item.CodigoBarras == clave)
            .OrderBy(item => item.CodigoProveedor).Select(item => item.CodigoProveedor).ToListAsync(ct).ConfigureAwait(false);
        var medidas = await Contexto.MedidasProducto.Where(item => item.CodigoBarras == clave && item.Medida != null)
            .Select(item => item.Medida!).OrderBy(item => item.Nombre).AsNoTracking().ToListAsync(ct).ConfigureAwait(false);
        var tallas = await Contexto.TallasProducto.AsNoTracking().Include(item => item.Talla)
            .Where(item => item.CodigoBarras == clave).OrderBy(item => item.IdTalla).ToListAsync(ct).ConfigureAwait(false);
        var fechas = await Contexto.FechasProducto.AsNoTracking().Where(item => item.CodigoBarras == clave)
            .OrderBy(item => item.Adquisicion).ThenBy(item => item.Id).ToListAsync(ct).ConfigureAwait(false);
        return new(producto, codigos, medidas, tallas, fechas);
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

    public async Task<string?> ObtenerMotivoRelacionBajaFisicaAsync(
        string codigoBarras,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoBarras);

        if (await Contexto.DetallesCompra.AnyAsync(detalle => detalle.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene una compra asociada que debe conservarse.";
        }

        if (await Contexto.DetallesPrestamo.AnyAsync(detalle => detalle.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene préstamos asociados que deben conservarse.";
        }

        if (await Contexto.DetallesMovimiento.AnyAsync(detalle => detalle.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene movimientos asociados que deben conservarse.";
        }

        if (await Contexto.Bajas.AnyAsync(baja => baja.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene bajas históricas asociadas que deben conservarse.";
        }

        if (await Contexto.CodigosProveedorProducto.AnyAsync(codigo => codigo.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene códigos comerciales asociados.";
        }

        if (await Contexto.FechasProducto.AnyAsync(fecha => fecha.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene fechas de producto asociadas.";
        }

        if (await Contexto.MedidasProducto.AnyAsync(medida => medida.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene una medida asociada.";
        }

        if (await Contexto.TallasProducto.AnyAsync(talla => talla.CodigoBarras == codigoBarras, cancellationToken).ConfigureAwait(false))
        {
            return "Tiene tallas asociadas.";
        }

        return null;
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

    protected override IQueryable<Proveedor> ConsultaPaginada
        => Consultar().AsNoTracking().Include(item => item.AreaProveedor);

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
