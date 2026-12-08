using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using Rerum.Application.Abstractions;
using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Domain.Entidades;
using Rerum.Server.Autorizacion;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

public static class CatalogosInventarioEndpoints
{
    public static void MapCatalogosInventarioEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var grupo = app.MapGroup("/api/catalogos").RequireAuthorization(PoliticasRerum.Administrador);
        MapCatalogo<CategoriaArea, CategoriaAreaDto, GuardarCategoriaAreaRequest>(grupo, "/categorias-area",
            (servicio, buscar, pagina, tamano, ct) => servicio.CategoriasAsync(buscar, pagina, tamano, ct),
            (servicio, id, datos, ct) => servicio.GuardarCategoriaAsync(id, datos.NombreArea, datos.CodigoPrefijo, ct),
            item => new() { Id = item.Id, NombreArea = item.NombreArea, CodigoPrefijo = item.CodigoPrefijo });
        MapCatalogo<Medida, MedidaDto, GuardarCatalogoSimpleRequest>(grupo, "/medidas",
            (servicio, buscar, pagina, tamano, ct) => servicio.MedidasAsync(buscar, pagina, tamano, ct),
            (servicio, id, datos, ct) => servicio.GuardarMedidaAsync(id, datos.Nombre, ct),
            item => new() { Id = item.Id, Nombre = item.Nombre });
        MapCatalogo<Talla, TallaDto, GuardarCatalogoSimpleRequest>(grupo, "/tallas",
            (servicio, buscar, pagina, tamano, ct) => servicio.TallasAsync(buscar, pagina, tamano, ct),
            (servicio, id, datos, ct) => servicio.GuardarTallaAsync(id, datos.Nombre, ct),
            item => new() { Id = item.Id, Nombre = item.Nombre });
    }

    private static void MapCatalogo<T, TDto, TRequest>(RouteGroupBuilder grupo, string ruta,
        Func<CatalogosInventarioService, string?, int, int, CancellationToken, Task<PaginaCatalogo<T>>> consultar,
        Func<CatalogosInventarioService, int?, TRequest, CancellationToken, Task<T>> guardar,
        Func<T, TDto> convertir) where TRequest : class
    {
        grupo.MapGet(ruta, (CatalogosInventarioService servicio, string? buscar, int? pagina, int? tamanoPagina, CancellationToken ct) =>
            EjecutarAsync(async () =>
            {
                int tamano = Math.Clamp(tamanoPagina ?? 20, 1, SolicitudPaginacion.TamanoMaximo);
                int numero = Math.Clamp(pagina ?? 1, 1, int.MaxValue / tamano);
                var resultado = await consultar(servicio, buscar, numero, tamano, ct).ConfigureAwait(false);
                return Results.Ok(new RespuestaPaginada<TDto>
                {
                    Elementos = resultado.Elementos.Select(convertir).ToArray(),
                    Total = resultado.Total,
                    Pagina = numero,
                    TamanoPagina = tamano
                });
            }));
        grupo.MapPost(ruta, (CatalogosInventarioService servicio, TRequest datos, CancellationToken ct) =>
            EjecutarAsync(async () => Results.Json(convertir(await guardar(servicio, null, datos, ct).ConfigureAwait(false)),
                statusCode: StatusCodes.Status201Created)))
            .RequireAuthorization(PoliticasRerum.PuedeGestionarCatalogos);
        grupo.MapPut(ruta + "/{id:int:min(1)}", (CatalogosInventarioService servicio, int id, TRequest datos, CancellationToken ct) =>
            EjecutarAsync(async () => Results.Ok(convertir(await guardar(servicio, id, datos, ct).ConfigureAwait(false)))))
            .RequireAuthorization(PoliticasRerum.PuedeGestionarCatalogos);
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
                errores: new Dictionary<string, string[]> { [error.Campo] = [error.Message] });
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return ErroresOperaciones.Error(StatusCodes.Status409Conflict, "catalogo_duplicado", "Ya existe un registro con esos datos.");
        }
        catch (ConflictoOperacionException)
        {
            return ErroresOperaciones.Error(StatusCodes.Status409Conflict, "catalogo_duplicado", "Ya existe un registro con esos datos.");
        }
        catch (Exception error) when (ErroresOperaciones.Traducir(error) is not null)
        {
            return ErroresOperaciones.Traducir(error)!;
        }
    }
}
