using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Rerum.Application.Catalogos;
using Rerum.Application.Productos;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Productos;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Archivos;
using Rerum.Server.Autorizacion;
using Rerum.Server.Configuration;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

public static class ProductosEndpoints
{
    public static void MapProductosEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var grupo = app.MapGroup("/api/productos").RequireAuthorization(politica =>
            politica.RequireAuthenticatedUser().RequireRole("r_admin", "r_asistente"));
        grupo.MapGet("", ListarAsync);
        grupo.MapGet("/detalle", DetalleAsync);
        grupo.MapGet("/categorias", (CatalogosInventarioService catalogos, int? pagina, CancellationToken ct) =>
            EjecutarAsync(async () =>
            {
                int numero = Math.Clamp(pagina ?? 1, 1, int.MaxValue / 100);
                var resultado = await catalogos.CategoriasAsync(null, numero, 100, ct).ConfigureAwait(false);
                return Results.Ok(new RespuestaPaginada<CategoriaAreaDto>
                {
                    Elementos = resultado.Elementos.Select(item => new CategoriaAreaDto
                    {
                        Id = item.Id,
                        NombreArea = item.NombreArea,
                        CodigoPrefijo = item.CodigoPrefijo
                    }).ToArray(),
                    Total = resultado.Total,
                    Pagina = numero,
                    TamanoPagina = 100
                });
            }));
        grupo.MapGet("/imagen", ImagenAsync);
        grupo.MapPut("/detalle", EditarAsync)
            .RequireAuthorization(PoliticasRerum.Administrador, PoliticasRerum.PuedeEscribir);
    }

    private static Task<IResult> ListarAsync(string? buscar, int? idCategoria, string? tipo, string? estado, string? estadoOperativo,
        int? pagina, int? tamanoPagina, ProductosService servicio, CancellationToken ct)
        => EjecutarAsync(async () =>
        {
            int tamano = Math.Clamp(tamanoPagina ?? 20, 1, SolicitudPaginacion.TamanoMaximo);
            int numero = Math.Clamp(pagina ?? 1, 1, int.MaxValue / tamano);
            if (idCategoria is <= 0)
            {
                throw new CampoCatalogoInvalidoException("IdCategoria", "Seleccione una categoría válida.");
            }

            var resultado = await servicio.BuscarAsync(buscar, idCategoria, Parsear<TipoProducto>(tipo, "Tipo"),
                Parsear<EstadoProducto>(estado, "Estado"), numero, tamano,
                Parsear<EstadoOperativoProducto>(estadoOperativo, "EstadoOperativo"), ct).ConfigureAwait(false);
            return Results.Ok(new RespuestaPaginada<ProductoDto>
            {
                Elementos = resultado.Elementos.Select(Convertir).ToArray(),
                Total = resultado.Total,
                Pagina = numero,
                TamanoPagina = tamano
            });
        });

    private static Task<IResult> DetalleAsync(string codigo, bool? seleccion, ProductosService servicio, CancellationToken ct)
        => EjecutarAsync(async () => Results.Ok(Convertir(seleccion == true
            ? await servicio.SeleccionarPorCodigoAsync(codigo, ct).ConfigureAwait(false)
            : await servicio.DetalleAsync(codigo, ct).ConfigureAwait(false))));

    private static Task<IResult> EditarAsync(string codigo, EditarDatosProductoRequest datos, ProductosService servicio, CancellationToken ct)
        => EjecutarAsync(async () => Results.Ok(Convertir(await servicio.EditarAsync(codigo,
            new(datos.IdCategoria, datos.Nombre, datos.Marca, datos.Modelo, datos.Serie, datos.StockMinimo, datos.LeadTimeDias),
            ct).ConfigureAwait(false))));

    private static Task<IResult> ImagenAsync(string codigo, ProductosService servicio, RutasAlmacenamiento rutas, CancellationToken ct)
        => EjecutarAsync(async () =>
        {
            var detalle = await servicio.DetalleAsync(codigo, ct).ConfigureAwait(false);
            var imagen = await ImagenesProducto.LeerAsync(rutas.Imagenes, detalle.Producto.Imagen, ct).ConfigureAwait(false);
            return imagen is null ? ErrorApi.Resultado(StatusCodes.Status404NotFound, "imagen_no_disponible", "No hay imagen disponible.")
                : Results.Ok(new ImagenProductoDto(imagen));
        });

    private static ProductoDto Convertir(Producto producto) => new()
    {
        CodigoBarras = producto.CodigoBarras,
        IdCategoria = producto.IdCategoria,
        CategoriaArea = producto.Categoria?.NombreArea ?? "",
        Nombre = producto.Nombre,
        Tipo = producto.Tipo.ToString(),
        Marca = producto.Marca,
        Modelo = producto.Modelo,
        Serie = producto.Serie,
        CantidadActual = producto.CantidadActual,
        StockMinimo = producto.StockMinimo,
        EstadoOperativo = producto.EstadoOperativo.ACodigo(),
        Imagen = string.IsNullOrWhiteSpace(producto.Imagen) ? null : "/api/productos/imagen?codigo=" + Uri.EscapeDataString(producto.CodigoBarras),
        LeadTimeDias = producto.LeadTimeDias,
        FechaRegistro = producto.FechaRegistro,
        Estado = producto.Estado.ACodigo(),
        EsActivo = producto.EsActivo
    };

    private static DetalleProductoDto Convertir(DetalleProducto detalle) => new(Convertir(detalle.Producto), detalle.CodigosProveedor,
        detalle.Medidas.Select(item => new MedidaDto { Id = item.Id, Nombre = item.Nombre }).ToArray(),
        detalle.Tallas.Select(item => new TallaAsignadaDto(item.IdTalla, item.Talla?.Nombre ?? "", item.CantidadTalla)).ToArray(),
        detalle.Fechas.Select(item => new FechasProductoDto(item.Adquisicion, item.Fabricacion, item.Caducidad)).ToArray());

    private static T? Parsear<T>(string? valor, string campo) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        string nombre = valor.Trim().Replace("_", string.Empty, StringComparison.Ordinal);
        foreach (var opcion in Enum.GetValues<T>())
        {
            if (string.Equals(nombre, opcion.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return opcion;
            }
        }

        throw new CampoCatalogoInvalidoException(campo, "Seleccione una opción válida.");
    }

    private static async Task<IResult> EjecutarAsync(Func<Task<IResult>> ejecutar)
    {
        try
        {
            return await ejecutar().ConfigureAwait(false);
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
