using Rerum.Application.Abstractions;
using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Productos;

public sealed record DetalleProducto(Producto Producto, IReadOnlyList<string> CodigosProveedor,
    IReadOnlyList<Medida> Medidas, IReadOnlyList<TallaProducto> Tallas, IReadOnlyList<FechaProducto> Fechas);

public sealed record EdicionProducto(int IdCategoria, string Nombre, string? Marca, string? Modelo,
    string? Serie, decimal StockMinimo, int? LeadTimeDias);

public sealed class ProductosService(IUnidadDeTrabajo unidad)
{
    public Task<(IReadOnlyList<Producto> Elementos, int Total)> BuscarAsync(string? buscar, int? categoria,
        TipoProducto? tipo, EstadoProducto? estado, int pagina, int tamano, EstadoOperativoProducto? estadoOperativo = null, CancellationToken ct = default)
        => unidad.Productos.BuscarAsync(string.IsNullOrWhiteSpace(buscar) ? null
            : CatalogosInventarioService.ValidarCampo(buscar, 300, "Buscar"), categoria, tipo, estado, pagina, tamano, estadoOperativo, ct);

    public async Task<DetalleProducto> DetalleAsync(string codigo, CancellationToken ct)
        => await unidad.Productos.ObtenerDetalleAsync(ValidarCodigo(codigo), ct).ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException("El producto no existe.");

    public async Task<DetalleProducto> SeleccionarPorCodigoAsync(string codigo, CancellationToken ct)
    {
        codigo = ValidarCodigo(codigo);
        if (await unidad.Productos.CodigoEsAmbiguoAsync(codigo, ct).ConfigureAwait(false))
        {
            throw new ConflictoOperacionException("El código coincide con productos distintos. Seleccione por nombre y código interno.");
        }

        return await DetalleAsync(codigo, ct).ConfigureAwait(false);
    }

    public async Task<DetalleProducto> EditarAsync(string codigo, EdicionProducto datos, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(datos);
        codigo = ValidarCodigo(codigo);
        string nombre = CatalogosInventarioService.ValidarCampo(datos.Nombre, 300, "Nombre");
        string? marca = Opcional(datos.Marca, "Marca");
        string? modelo = Opcional(datos.Modelo, "Modelo");
        string? serie = Opcional(datos.Serie, "Serie");
        if (datos.StockMinimo < 0 || datos.StockMinimo > 99999999.99m || decimal.Round(datos.StockMinimo, 2) != datos.StockMinimo)
        {
            throw new CampoCatalogoInvalidoException("StockMinimo", "Ingrese un mínimo válido con hasta dos decimales.");
        }

        if (datos.LeadTimeDias < 0)
        {
            throw new CampoCatalogoInvalidoException("LeadTimeDias", "El tiempo de entrega no puede ser negativo.");
        }

        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await EfectosInventario.BloquearActivosAsync(unidad, ct).ConfigureAwait(false);
            Producto producto = await unidad.Productos.ObtenerPorIdAsync(codigo, ct).ConfigureAwait(false)
                ?? throw new RecursoNoEncontradoException("El producto no existe.");
            if (producto.Estado == EstadoProducto.Baja)
            {
                throw new ConflictoOperacionException("Un producto dado de baja conserva sus datos históricos.");
            }

            if (datos.IdCategoria <= 0 ||
                await unidad.CategoriasArea.ObtenerPorIdAsync(datos.IdCategoria, ct).ConfigureAwait(false) is null)
            {
                throw new CampoCatalogoInvalidoException("IdCategoria", "Seleccione una categoría de inventario existente.");
            }

            producto.IdCategoria = datos.IdCategoria;
            producto.Nombre = nombre;
            producto.Marca = marca;
            producto.Modelo = modelo;
            producto.Serie = serie;
            producto.StockMinimo = datos.StockMinimo;
            producto.LeadTimeDias = datos.LeadTimeDias;
            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            var detalle = await DetalleAsync(codigo, ct).ConfigureAwait(false);
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
            return detalle;
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    // Purchases must call this inside their write transaction and insert before releasing the lock.
    public async Task<string> PrepararCodigoNuevoAsync(int idCategoria, string sufijo, CancellationToken ct)
    {
        await EfectosInventario.BloquearActivosAsync(unidad, ct).ConfigureAwait(false);
        await unidad.BloquearOperacionAsync(CatalogosInventarioService.ClaveBloqueo, 1, ct).ConfigureAwait(false);
        CategoriaArea categoria = await unidad.CategoriasArea.ObtenerPorIdAsync(idCategoria, ct).ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException("La categoría no existe.");
        string codigo = FormarCodigoNuevo(categoria.CodigoPrefijo, sufijo);
        if (await unidad.Productos.ObtenerDetalleAsync(codigo, ct).ConfigureAwait(false) is not null ||
            await unidad.Bajas.ExisteAsync(baja => baja.CodigoBarrasSnapshot == codigo, ct).ConfigureAwait(false))
        {
            throw new ConflictoOperacionException("Ese código ya identifica un producto.");
        }

        return codigo;
    }

    public static string FormarCodigoNuevo(string prefijo, string sufijo)
    {
        string parteArea = CatalogosInventarioService.ValidarCampo(prefijo, 10, "Prefijo");
        string parteProducto = CatalogosInventarioService.ValidarCampo(sufijo, 39, "Sufijo");
        string codigo = (parteArea + "-" + parteProducto).ToUpperInvariant();
        if (codigo.Any(c => c is not (>= 'A' and <= 'Z' or >= '0' and <= '9' or '-')))
        {
            throw new CampoCatalogoInvalidoException("Codigo", "Use letras A-Z, dígitos o guiones.");
        }

        return codigo;
    }

    public static string ValidarCodigo(string codigo)
        => CatalogosInventarioService.ValidarCampo(codigo, 50, "Codigo");

    private static string? Opcional(string? valor, string campo)
        => string.IsNullOrWhiteSpace(valor) ? null : CatalogosInventarioService.ValidarCampo(valor, 50, campo);
}
