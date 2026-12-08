using Rerum.Application.Abstractions;
using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Application.Proveedores;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Comun;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Server.Autorizacion;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

public static class AdquisicionesEndpoints
{
    public static void MapAdquisicionesEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var proveedores = app.MapGroup("/api/proveedores").RequireAuthorization(PoliticasRerum.Administrador);
        proveedores.MapGet("", (ProveedoresService servicio, string? buscar, int? idArea, int? pagina, int? tamanoPagina, CancellationToken ct) =>
            EjecutarAsync(async () =>
            {
                var (numero, tamano) = Pagina(pagina, tamanoPagina);
                return Results.Ok(ConvertirPagina(await servicio.BuscarAsync(buscar, idArea, numero, tamano, ct)
                    .ConfigureAwait(false), numero, tamano, ProveedorDtoDesde));
            }));
        proveedores.MapGet("/areas", (ProveedoresService servicio, int? pagina, CancellationToken ct) =>
            EjecutarAsync(async () =>
            {
                var (numero, tamano) = Pagina(pagina, 100);
                return Results.Ok(ConvertirPagina(await servicio.AreasAsync(numero, tamano, ct).ConfigureAwait(false),
                    numero, tamano, AreaDtoDesde));
            }));
        proveedores.MapPost("/areas", (ProveedoresService servicio, GuardarAreaRequest datos, CancellationToken ct) =>
            EjecutarAsync(async () => Results.Json(AreaDtoDesde(await servicio.CrearAreaAsync(datos.Nombre, ct)
                .ConfigureAwait(false)), statusCode: StatusCodes.Status201Created)))
            .RequireAuthorization(PoliticasRerum.PuedeGestionarProveedores);
        proveedores.MapPost("", (ProveedoresService servicio, GuardarProveedorRequest datos, CancellationToken ct) =>
            EscribirProveedorAsync(servicio, null, datos, ct))
            .RequireAuthorization(PoliticasRerum.PuedeGestionarProveedores);
        proveedores.MapPut("/{id:int:min(1)}", (ProveedoresService servicio, int id, GuardarProveedorRequest datos, CancellationToken ct) =>
            EscribirProveedorAsync(servicio, id, datos, ct))
            .RequireAuthorization(PoliticasRerum.PuedeGestionarProveedores);

        var compras = app.MapGroup("/api/compras").RequireAuthorization(PoliticasRerum.Administrador);
        compras.MapGet("", ListarComprasAsync);
        compras.MapGet("/{id:int:min(1)}", (ComprasService servicio, int id, CancellationToken ct) =>
            EjecutarAsync(async () => Results.Ok(CompraDtoDesde(await servicio.DetalleAsync(id, ct).ConfigureAwait(false)))));
        compras.MapPost("", RegistrarCompraAsync).RequireAuthorization(PoliticasRerum.PuedeComprar);
    }

    private static Task<IResult> EscribirProveedorAsync(ProveedoresService servicio, int? id, GuardarProveedorRequest datos, CancellationToken ct)
        => EjecutarAsync(async () => Results.Json(ProveedorDtoDesde(await servicio.GuardarAsync(id,
            new(datos.IdAreaProveedor, datos.Codigo, datos.Nombre, datos.Telefono, datos.CorreoContacto, datos.Descripcion, datos.LeadTimeDias),
            ct).ConfigureAwait(false)), statusCode: id is null ? StatusCodes.Status201Created : StatusCodes.Status200OK));

    private static Task<IResult> ListarComprasAsync(ComprasService servicio, int? idProveedor, string? estado,
        DateOnly? desde, DateOnly? hasta, int? id, int? pagina, int? tamanoPagina, CancellationToken ct)
        => EjecutarAsync(async () =>
        {
            if (desde > hasta)
            {
                throw new CampoCatalogoInvalidoException("Desde", "La fecha inicial no puede superar la final.");
            }

            EstadoCompra? filtro = string.IsNullOrWhiteSpace(estado) ? null
                : Enum.GetValues<EstadoCompra>().Where(item => string.Equals(item.ACodigo(), estado, StringComparison.OrdinalIgnoreCase))
                    .Select(item => (EstadoCompra?)item).FirstOrDefault()
                        ?? throw new CampoCatalogoInvalidoException("Estado", "Seleccione un estado válido.");
            var (numero, tamano) = Pagina(pagina, tamanoPagina);
            var datos = await servicio.BuscarAsync(idProveedor, filtro, desde, hasta, id, numero, tamano, ct).ConfigureAwait(false);
            return Results.Ok(ConvertirPagina(datos, numero, tamano, CompraDtoDesde));
        });

    private static Task<IResult> RegistrarCompraAsync(ComprasService servicio, CrearCompraRequest datos, CancellationToken ct)
        => EjecutarAsync(async () =>
        {
            if (datos.Detalles is null || datos.Detalles.Count is < 1 or > 100 || datos.Detalles.Any(item => item is null))
            {
                throw new CampoCatalogoInvalidoException("Detalles", "Ingrese entre 1 y 100 detalles válidos.");
            }

            var lineas = datos.Detalles.Select(detalle => new LineaAdquisicion(detalle.CodigoBarras, detalle.Cantidad,
                detalle.PrecioUnitario, detalle.ProductoNuevo is { } alta ? new AltaEnCompra(
                    alta.IdCategoria, alta.Nombre, ParsearTipo(alta.Tipo),
                    alta.Marca, alta.Modelo, alta.Serie, alta.StockMinimo, alta.LeadTimeDias, alta.CodigoProveedor,
                    alta.IdMedida, MapearTallas(alta.Tallas)) : null)).ToArray();
            var compra = await servicio.RegistrarAsync(datos.IdProveedor, datos.Fecha, lineas, datos.ConfirmarAltas, ct)
                .ConfigureAwait(false);
            return Results.Created($"/api/compras/{compra.Id}", CompraDtoDesde(compra));
        });

    private static CantidadPorTalla[] MapearTallas(IReadOnlyList<CantidadPorTallaRequest>? tallas)
    {
        if (tallas?.Any(item => item is null) == true)
        {
            throw new CampoCatalogoInvalidoException("Tallas", "Las filas de talla deben incluir sus cantidades.");
        }

        return tallas?.Select(item => new CantidadPorTalla(item.IdTalla, item.Cantidad)).ToArray() ?? [];
    }

    private static TipoProducto ParsearTipo(string valor)
        => valor?.ToUpperInvariant() switch
        {
            "ACTIVO" => TipoProducto.Activo,
            "CONSUMIBLE" => TipoProducto.Consumible,
            _ => throw new CampoCatalogoInvalidoException("Tipo", "Seleccione Activo o Consumible.")
        };

    private static AreaProveedorDto AreaDtoDesde(AreaProveedor item) => new() { Id = item.Id, Nombre = item.Nombre };

    private static ProveedorDto ProveedorDtoDesde(Proveedor item) => new()
    {
        Id = item.Id,
        IdAreaProveedor = item.IdAreaProveedor,
        AreaProveedor = item.AreaProveedor?.Nombre ?? "",
        Codigo = item.Codigo,
        Nombre = item.Nombre,
        Telefono = item.Telefono,
        CorreoContacto = item.CorreoContacto,
        Descripcion = item.Descripcion,
        LeadTimeDias = item.LeadTimeDias
    };

    private static CompraDto CompraDtoDesde(Compra item) => new()
    {
        Id = item.Id,
        IdProveedor = item.IdProveedor,
        Proveedor = item.Proveedor?.Nombre ?? "",
        IdAdmin = item.IdAdmin,
        IdAutoriza = item.IdAutoriza,
        Fecha = item.Fecha,
        Monto = item.Monto,
        Estado = item.Estado.ACodigo(),
        FechaHoraSolicitud = item.FechaHoraSolicitud,
        FechaHoraAutorizacion = item.FechaHoraAutorizacion,
        MotivoRechazo = item.MotivoRechazo,
        Detalles = item.Detalles.OrderBy(d => d.Id).Select(d => new DetalleCompraDto
        {
            Id = d.Id,
            CodigoBarras = d.CodigoBarras,
            Producto = d.Producto?.Nombre ?? "",
            Cantidad = d.Cantidad,
            PrecioUnitario = d.PrecioUnitario,
            Monto = d.Monto
        }).ToArray()
    };

    private static (int Numero, int Tamano) Pagina(int? numero, int? tamano)
    {
        int limite = Math.Clamp(tamano ?? 20, 1, SolicitudPaginacion.TamanoMaximo);
        return (Math.Clamp(numero ?? 1, 1, int.MaxValue / limite), limite);
    }

    private static RespuestaPaginada<TDto> ConvertirPagina<T, TDto>(PaginaCatalogo<T> datos, int pagina, int tamano,
        Func<T, TDto> convertir) => new()
        {
            Elementos = datos.Elementos.Select(convertir).ToArray(),
            Pagina = pagina,
            TamanoPagina = tamano,
            Total = datos.Total
        };

    private static async Task<IResult> EjecutarAsync(Func<Task<IResult>> ejecutar)
    {
        try
        {
            return await ejecutar().ConfigureAwait(false);
        }
        catch (CodigoProveedorDuplicadoException error)
        {
            return ErrorApi.Resultado(StatusCodes.Status409Conflict, "proveedor_duplicado", error.Message,
                new Dictionary<string, string[]> { ["Codigo"] = [error.Message] });
        }
        catch (CampoCatalogoInvalidoException error)
        {
            return ErrorApi.Resultado(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa los datos ingresados.",
                new Dictionary<string, string[]> { [error.Campo] = [error.Message] });
        }
        catch (Exception error) when (ErroresOperaciones.Traducir(error) is not null)
        {
            return ErroresOperaciones.Traducir(error)!;
        }
    }
}
