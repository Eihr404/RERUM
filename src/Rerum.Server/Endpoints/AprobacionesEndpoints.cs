using Microsoft.AspNetCore.Http;
using Rerum.Application.Aprobaciones;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Comun;
using Rerum.Domain.Comun;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

/// <summary>Endpoints de consulta y resolución de aprobaciones.</summary>
public static class AprobacionesEndpoints
{
    public static IEndpointRouteBuilder MapAprobacionesEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/aprobaciones")
            .RequireAuthorization(PoliticasRerum.PuedeAprobar);

        grupo.MapGet("/pendientes", async (
            IAprobacionesService aprobaciones,
            CancellationToken cancellationToken) =>
        {
            BandejaAprobacionesResultado resultado = await aprobaciones
                .ListarPendientesAsync(cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new BandejaAprobacionesDto
            {
                Compras = resultado.Compras.Select(MapearSolicitud).ToArray(),
                Movimientos = resultado.Movimientos.Select(MapearSolicitud).ToArray(),
                Prestamos = resultado.Prestamos.Select(MapearSolicitud).ToArray(),
                Bajas = resultado.Bajas.Select(MapearSolicitud).ToArray()
            });
        });

        MapearRutas(grupo, "compras", TipoSolicitudAprobacion.Compra);
        MapearRutas(grupo, "movimientos", TipoSolicitudAprobacion.Movimiento);
        MapearRutas(grupo, "prestamos", TipoSolicitudAprobacion.Prestamo);
        MapearRutas(grupo, "bajas", TipoSolicitudAprobacion.Baja);

        return rutas;
    }

    private static void MapearRutas(
        RouteGroupBuilder grupo,
        string modulo,
        TipoSolicitudAprobacion tipo)
    {
        grupo.MapPost($"/{modulo}/{{id:int}}/aprobar", (
            int id,
            IAprobacionesService aprobaciones,
            CancellationToken cancellationToken) => ResolverAsync(
                aprobaciones,
                tipo,
                id,
                aprobar: true,
                motivo: null,
                cancellationToken: cancellationToken));

        grupo.MapPost($"/{modulo}/{{id:int}}/rechazar", (
            int id,
            MotivoRechazoRequest? solicitud,
            IAprobacionesService aprobaciones,
            CancellationToken cancellationToken) => ResolverAsync(
                aprobaciones,
                tipo,
                id,
                aprobar: false,
                motivo: solicitud?.Motivo,
                cancellationToken: cancellationToken));
    }

    private static async Task<IResult> ResolverAsync(
        IAprobacionesService aprobaciones,
        TipoSolicitudAprobacion tipo,
        int id,
        bool aprobar,
        string? motivo,
        CancellationToken cancellationToken)
    {
        try
        {
            await aprobaciones.ResolverAsync(tipo, id, aprobar, motivo, cancellationToken)
                .ConfigureAwait(false);
            return Results.NoContent();
        }
        catch (SolicitudAprobacionNoEncontradaException ex)
        {
            return Error(StatusCodes.Status404NotFound, "solicitud_no_encontrada", ex.Message);
        }
        catch (ReglaNegocioException ex)
        {
            return Error(StatusCodes.Status409Conflict, "solicitud_no_pendiente", ex.Message);
        }
        catch (ArgumentException ex)
        {
            return Error(StatusCodes.Status400BadRequest, "datos_invalidos", ex.Message);
        }
    }

    private static IResult Error(int estado, string codigo, string mensaje)
        => Results.Json(new RespuestaError
        {
            Codigo = codigo,
            Mensaje = mensaje
        }, statusCode: estado);

    private static SolicitudPendienteDto MapearSolicitud(AprobacionPendiente solicitud) => new()
    {
        Tipo = solicitud.Tipo,
        Id = solicitud.Id,
        Solicitante = solicitud.Solicitante,
        FechaHoraSolicitud = solicitud.FechaHoraSolicitud,
        Resumen = solicitud.Resumen
    };
}
