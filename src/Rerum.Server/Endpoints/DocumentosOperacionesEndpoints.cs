using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Contracts.Documentos;
using Rerum.Server.Autorizacion;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

public static class DocumentosOperacionesEndpoints
{
    public static IEndpointRouteBuilder MapDocumentosOperacionesEndpoints(this IEndpointRouteBuilder rutas)
    {
        MapearDescarga(rutas, "/api/movimientos", false);
        MapearDescarga(rutas, "/prestamos", true);
        rutas.MapPost("/prestamos/{id:int:min(1)}/documentos/adjuntar",
            (int id, ArchivoDocumentoDto archivo, DocumentosOperacionesService servicio, CancellationToken ct) =>
                EjecutarAsync(async () =>
                {
                    int documento = await servicio.AdjuntarPrestamoAsync(id, new(archivo.Nombre, archivo.Contenido, archivo.IdCarga), ct).ConfigureAwait(false);
                    return Results.Ok(new { Id = documento });
                })).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(15 * 1024 * 1024))
            .RequireAuthorization(PoliticasRerum.PuedeSolicitarOperacion);
        return rutas;
    }

    private static void MapearDescarga(IEndpointRouteBuilder rutas, string prefijo, bool prestamo)
    {
        rutas.MapGet(prefijo + "/{id:int:min(1)}/documentos/{documento:int:min(1)}/contenido",
            (int id, int documento, DocumentosOperacionesService servicio, HttpContext contexto, CancellationToken ct) =>
                EjecutarAsync(async () =>
                {
                    var archivo = await servicio.DescargarAsync(prestamo, id, documento, ct).ConfigureAwait(false);
                    contexto.Response.Headers.CacheControl = "no-store";
                    return Results.Ok(new ArchivoDocumentoDto(archivo.Nombre, archivo.Contenido));
                })).RequireAuthorization();
    }

    private static async Task<IResult> EjecutarAsync(Func<Task<IResult>> operacion)
    {
        try
        {
            return await operacion().ConfigureAwait(false);
        }
        catch (CampoCatalogoInvalidoException error)
        {
            return ErrorApi.Resultado(StatusCodes.Status400BadRequest, "documento_invalido", error.Message);
        }
        catch (Exception error) when (ErroresOperaciones.Traducir(error) is not null)
        {
            return ErroresOperaciones.Traducir(error)!;
        }
    }
}
