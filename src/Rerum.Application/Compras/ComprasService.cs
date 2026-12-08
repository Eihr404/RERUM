using System.Security.Cryptography;
using System.Text.Json;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Application.Productos;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Compras;

public sealed record AltaEnCompra(int Categoria, string Nombre, TipoProducto Tipo,
    string? Marca, string? Modelo, string? Serie, decimal Minimo, int? Entrega, string? Alternativo,
    int? Medida, IReadOnlyList<CantidadPorTalla> Tallas);

public sealed record LineaAdquisicion(string? Codigo, decimal Cantidad, decimal Precio, AltaEnCompra? Alta);

public sealed partial class ComprasService(IUnidadDeTrabajo unidad, IContextoUsuario identidad,
    ProductosService productos, TimeProvider reloj)
{
    public Task<PaginaCatalogo<Compra>> BuscarAsync(int? proveedor, EstadoCompra? estado, DateOnly? desde,
        DateOnly? hasta, int? numero, int pagina, int tamano, CancellationToken ct)
        => unidad.Compras.BuscarPaginaAsync(item => (!proveedor.HasValue || item.IdProveedor == proveedor)
            && (!estado.HasValue || item.Estado == estado) && (!desde.HasValue || item.Fecha >= desde)
            && (!hasta.HasValue || item.Fecha <= hasta) && (!numero.HasValue || item.Id == numero),
            items => items.OrderByDescending(item => item.Fecha).ThenByDescending(item => item.Id), pagina, tamano, ct);

    public async Task<Compra> DetalleAsync(int id, CancellationToken ct)
        => await unidad.Compras.ObtenerConDetallesAsync(id, ct).ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException("La compra no existe.");

    public async Task<Compra> RegistrarAsync(int proveedor, DateOnly fecha, IReadOnlyList<LineaAdquisicion> lineas,
        bool confirmarAltas, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(lineas);
        if (fecha == default || lineas.Count is < 1 or > 100)
        {
            throw new CampoCatalogoInvalidoException("Detalles", "Ingrese una fecha y entre 1 y 100 líneas.");
        }

        bool tieneAltas = lineas.Any(item => item.Alta is not null);
        if (tieneAltas && lineas.Any(item => item.Alta is null))
        {
            throw new CampoCatalogoInvalidoException("Detalles", "Registre las altas y las compras de consumibles existentes por separado.");
        }

        if (tieneAltas && !confirmarAltas)
        {
            throw new CampoCatalogoInvalidoException("ConfirmarAltas", "Confirme el alta y aprobación de la compra.");
        }

        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await unidad.BloquearGestionUsuariosAsync(ct).ConfigureAwait(false);
            Usuario actor = await OperadorCompras.ValidarAsync(unidad, identidad, ct).ConfigureAwait(false);
            await EfectosInventario.BloquearActivosAsync(unidad, ct).ConfigureAwait(false);
            await unidad.BloquearOperacionAsync(CatalogosInventarioService.ClaveBloqueo, 1, ct).ConfigureAwait(false);
            var empresa = await unidad.Proveedores.ObtenerPorIdAsync(proveedor, ct).ConfigureAwait(false)
                ?? throw new CampoCatalogoInvalidoException("IdProveedor", "Seleccione un proveedor existente.");
            var compra = new Compra
            {
                IdProveedor = proveedor,
                Proveedor = empresa,
                Fecha = fecha,
                IdAdmin = actor.Id,
                FechaHoraSolicitud = reloj.GetUtcNow()
            };
            HashSet<string> codigos = new(StringComparer.Ordinal);
            List<(Producto Producto, IReadOnlyList<CantidadPorTalla> Tallas)> altasPorTalla = [];
            foreach (var linea in lineas)
            {
                ValidarDecimal(linea.Cantidad, "Cantidad", positivo: true);
                ValidarDecimal(linea.Precio, "PrecioUnitario");
                if (linea.Alta is not null && !string.IsNullOrWhiteSpace(linea.Codigo))
                {
                    throw new CampoCatalogoInvalidoException("Detalles", "Cada línea debe identificar un producto nuevo o existente.");
                }

                Producto producto = linea.Alta is { } alta
                    ? await CrearProductoAsync(alta, linea.Cantidad, fecha, codigos, ct).ConfigureAwait(false)
                    : (await ObtenerConsumibleAsync(unidad, ProductosService.ValidarCodigo(linea.Codigo ?? ""), linea.Cantidad, ct).ConfigureAwait(false)).Producto;
                if (!codigos.Add(producto.CodigoBarras))
                {
                    throw new ConflictoOperacionException("Un código se repite dentro de la compra.");
                }

                var detalle = new DetalleCompra
                {
                    CodigoBarras = producto.CodigoBarras,
                    Producto = producto,
                    Cantidad = linea.Cantidad,
                    PrecioUnitario = linea.Precio
                };
                compra.Detalles.Add(detalle);
                compra.Monto += detalle.Monto;
                ValidarDecimal(compra.Monto, "Monto");
                if (linea.Alta?.Tallas is { Count: > 0 } tallas)
                {
                    altasPorTalla.Add((producto, tallas));
                }
            }

            compra.Validar();
            if (tieneAltas)
            {
                compra.Aprobar(actor.Id, reloj.GetUtcNow());
            }

            await unidad.Compras.AgregarAsync(compra, ct).ConfigureAwait(false);
            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            if (altasPorTalla.Count > 0)
            {
                await RegistrarAuditoriaDeAltasAsync(compra, actor.Id, altasPorTalla, ct).ConfigureAwait(false);
                await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            }
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
            return compra;
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task RegistrarAuditoriaDeAltasAsync(Compra compra, int actor,
        List<(Producto Producto, IReadOnlyList<CantidadPorTalla> Tallas)> altas, CancellationToken ct)
    {
        foreach (var (producto, tallas) in altas)
        {
            foreach (var talla in tallas)
            {
                var antes = new { idCompra = compra.Id, idTalla = talla.IdTalla, cantidadTalla = 0, cantidadActual = 0 };
                var despues = new
                {
                    idCompra = compra.Id,
                    idTalla = talla.IdTalla,
                    cantidadAdquirida = talla.Cantidad,
                    cantidadTalla = talla.Cantidad,
                    cantidadActual = producto.CantidadActual
                };
                await unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    Accion = "ALTA_COMPRA_TALLA",
                    Entidad = "producto",
                    IdEntidad = producto.CodigoBarras,
                    IdUsuario = actor,
                    FechaHora = compra.FechaHoraAutorizacion ?? compra.FechaHoraSolicitud,
                    DatosAntes = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(antes)),
                    DatosDespues = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(despues))
                }, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task<Producto> CrearProductoAsync(AltaEnCompra datos, decimal cantidad, DateOnly fecha,
        HashSet<string> codigos, CancellationToken ct)
    {
        if (!Enum.IsDefined(datos.Tipo) || (datos.Tipo == TipoProducto.Activo && cantidad != 1m))
        {
            throw new CampoCatalogoInvalidoException("Cantidad", "Cada activo nuevo debe registrarse como una unidad con su propio código.");
        }

        ValidarDecimal(datos.Minimo, "StockMinimo");
        await ControlExistencias.ValidarAltaAsync(unidad, datos.Tipo, datos.Medida, datos.Tallas, cantidad, ct).ConfigureAwait(false);

        string? alternativo = string.IsNullOrWhiteSpace(datos.Alternativo) ? null
            : ProductosService.ValidarCodigo(datos.Alternativo);
        if (alternativo is not null && (!codigos.Add(alternativo)
            || await unidad.Productos.ObtenerDetalleAsync(alternativo, ct).ConfigureAwait(false) is not null
            || await unidad.Bajas.ExisteAsync(item => item.CodigoBarrasSnapshot == alternativo, ct).ConfigureAwait(false)))
        {
            throw new CampoCatalogoInvalidoException("CodigoProveedor", "El código comercial ya está registrado.");
        }

        string codigo = await GenerarCodigoAsync(datos.Categoria, codigos, ct).ConfigureAwait(false);
        var producto = new Producto
        {
            CodigoBarras = codigo,
            IdCategoria = datos.Categoria,
            Tipo = datos.Tipo,
            Nombre = CatalogosInventarioService.ValidarCampo(datos.Nombre, 300, "Nombre"),
            Marca = Opcional(datos.Marca, "Marca"),
            Modelo = Opcional(datos.Modelo, "Modelo"),
            Serie = Opcional(datos.Serie, "Serie"),
            CantidadActual = cantidad,
            StockMinimo = datos.Minimo,
            LeadTimeDias = datos.Entrega,
            FechaRegistro = reloj.GetUtcNow()
        };
        producto.Validar();
        await unidad.Productos.AgregarAsync(producto, ct).ConfigureAwait(false);
        await unidad.Productos.RegistrarDatosAdquisicionAsync(producto, fecha, alternativo,
            datos.Medida, datos.Tallas, ct).ConfigureAwait(false);
        return producto;
    }

    private async Task<string> GenerarCodigoAsync(int categoria, HashSet<string> codigos, CancellationToken ct)
    {
        for (int intento = 0; intento < 12; intento++)
        {
            string sufijo = RandomNumberGenerator.GetHexString(12);
            try
            {
                string codigo = await productos.PrepararCodigoNuevoAsync(categoria, sufijo, ct).ConfigureAwait(false);
                if (!codigos.Contains(codigo))
                {
                    return codigo;
                }
            }
            catch (ConflictoOperacionException)
            {
                // El identificador ya está reservado o pertenece a un registro histórico.
                ct.ThrowIfCancellationRequested();
            }
        }

        throw new ConflictoOperacionException("No se pudo reservar un código interno. Reintente la compra.");
    }

    private static async Task<(Producto Producto, DetalleProducto Control)> ObtenerConsumibleAsync(IUnidadDeTrabajo unidad, string codigo, decimal cantidad, CancellationToken ct)
    {
        Producto producto = await unidad.Productos.ObtenerPorIdAsync(codigo, ct).ConfigureAwait(false)
            is { Tipo: TipoProducto.Consumible, Estado: EstadoProducto.Disponible } item
            ? item : throw new ConflictoOperacionException("Seleccione un consumible disponible por su código interno.");
        var detalle = await unidad.Productos.ObtenerDetalleAsync(codigo, ct).ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException("No se pudo consultar el control de existencias.");
        ControlExistencias.ValidarReposicion(detalle, cantidad);
        return (producto, detalle);
    }

    private static async Task IngresarConsumibleAsync(IUnidadDeTrabajo unidad, Producto producto, decimal cantidad,
        DateOnly fecha, CancellationToken ct)
    {
        ValidarDecimal(cantidad, "Cantidad", positivo: true);
        ValidarDecimal(producto.CantidadActual + cantidad, "Existencias");
        producto.RegistrarEntrada(cantidad);
        await unidad.Productos.RegistrarDatosAdquisicionAsync(producto, fecha, null, null, [], ct).ConfigureAwait(false);
    }

    private static string? Opcional(string? valor, string campo)
        => string.IsNullOrWhiteSpace(valor) ? null : CatalogosInventarioService.ValidarCampo(valor, 50, campo);

    internal static void ValidarDecimal(decimal valor, string campo, bool positivo = false)
    {
        if (valor < 0 || (positivo && valor == 0) || valor > 99999999.99m || decimal.Round(valor, 2) != valor)
        {
            throw new CampoCatalogoInvalidoException(campo, "Ingrese un importe o cantidad dentro del rango con hasta dos decimales.");
        }
    }
}
