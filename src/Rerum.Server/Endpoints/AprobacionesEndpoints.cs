using Microsoft.AspNetCore.Http;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Movimientos;
using Rerum.Domain.Comun;
using Rerum.Server.Autorizacion;
using Rerum.Server.Errores;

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

        grupo.MapPost("/compras/{id:int:min(1)}/aprobar", AprobarCompraAsync);
        MapearRutas(grupo, "compras", TipoSolicitudAprobacion.Compra);
        grupo.MapPost("/movimientos/{id:int:min(1)}/aprobar", AprobarMovimientoAsync);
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
        if (tipo is not (TipoSolicitudAprobacion.Compra or TipoSolicitudAprobacion.Movimiento))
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
        }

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

    private static async Task<IResult> AprobarMovimientoAsync(int id, AprobarMovimientoRequest? solicitud,
        IAprobacionesService aprobaciones, CancellationToken ct)
    {
        try
        {
            if (solicitud is null)
            {
                return await ResolverAsync(aprobaciones, TipoSolicitudAprobacion.Movimiento, id, true, null, ct).ConfigureAwait(false);
            }

            var resultado = new Dictionary<string, IReadOnlyList<CantidadPorTalla>>(StringComparer.Ordinal);
            foreach (var linea in solicitud.Distribuciones ?? [])
            {
                if (linea is null || string.IsNullOrWhiteSpace(linea.CodigoBarras) || linea.Tallas is null
                    || linea.Tallas.Any(talla => talla is null)
                    || !resultado.TryAdd(linea.CodigoBarras, linea.Tallas.Select(talla => new CantidadPorTalla(talla.IdTalla, talla.Cantidad)).ToArray()))
                {
                    throw new CampoCatalogoInvalidoException("Tallas", "Ingrese una distribución por producto sin duplicados.");
                }
            }

            await aprobaciones.AprobarMovimientoAsync(id, resultado, ct).ConfigureAwait(false);
            return Results.NoContent();
        }
        catch (CampoCatalogoInvalidoException error)
        {
            return ErrorApi.Resultado(StatusCodes.Status409Conflict, "detalle_movimiento_invalido", error.Message,
                new Dictionary<string, string[]> { [error.Campo] = [error.Message] });
        }
        catch (Exception error) when (ErroresOperaciones.Traducir(error) is { } respuesta)
        {
            return respuesta;
        }
    }

    private static async Task<IResult> AprobarCompraAsync(int id, AprobarCompraRequest? solicitud,
        ComprasService compras, CancellationToken ct)
    {
        try
        {
            var distribuciones = solicitud?.Distribuciones ?? [];
            if (distribuciones.Any(item => item is null || item.Tallas is null || item.Tallas.Any(talla => talla is null)))
            {
                throw new CampoCatalogoInvalidoException("Distribuciones", "Cada detalle debe tener una distribución válida.");
            }

            await compras.AprobarConDistribucionAsync(id, distribuciones.Select(item =>
                new DistribucionDetalleCompra(item.IdDetalle, item.Tallas.Select(talla =>
                    new CantidadPorTalla(talla.IdTalla, talla.Cantidad)).ToArray())).ToArray(), ct).ConfigureAwait(false);
            return Results.NoContent();
        }
        catch (CampoCatalogoInvalidoException error)
        {
            return ErrorApi.Resultado(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa la distribución de la compra.",
                new Dictionary<string, string[]> { [error.Campo] = [error.Message] });
        }
        catch (ReglaNegocioException)
        {
            return Error(StatusCodes.Status409Conflict, "solicitud_no_pendiente", "Solo una compra pendiente puede aprobarse.");
        }
        catch (Exception error) when (ErroresOperaciones.Traducir(error) is not null)
        {
            return ErroresOperaciones.Traducir(error)!;
        }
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
        catch (Exception error) when ((tipo is TipoSolicitudAprobacion.Compra or TipoSolicitudAprobacion.Movimiento)
            && error is not ArgumentException && ErroresOperaciones.Traducir(error) is not null)
        {
            return ErroresOperaciones.Traducir(error)!;
        }
        catch (Rerum.Application.Catalogos.CampoCatalogoInvalidoException) when (tipo == TipoSolicitudAprobacion.Compra)
        {
            return Error(StatusCodes.Status409Conflict, "detalle_compra_invalido", "Revise las cantidades de la compra y las existencias.");
        }
        catch (CampoCatalogoInvalidoException error) when (tipo == TipoSolicitudAprobacion.Movimiento)
        {
            return ErrorApi.Resultado(StatusCodes.Status409Conflict, "detalle_movimiento_invalido", error.Message,
                new Dictionary<string, string[]> { [error.Campo] = [error.Message] });
        }
        catch (ArgumentException ex) when (ex.ParamName == "motivo")
        {
            return ErrorApi.Resultado(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa el motivo del rechazo.",
                new Dictionary<string, string[]> { ["motivo"] = ["Indica un motivo de 1 a 300 caracteres."] });
        }
        catch (ArgumentException)
        {
            return Error(StatusCodes.Status400BadRequest, "datos_invalidos", "La solicitud de aprobación contiene datos inválidos.");
        }
    }

    private static IResult Error(int estado, string codigo, string mensaje)
        => ErrorApi.Resultado(estado, codigo, mensaje);

    private static SolicitudPendienteDto MapearSolicitud(AprobacionPendiente solicitud) => new()
    {
        Tipo = solicitud.Tipo,
        Id = solicitud.Id,
        Solicitante = solicitud.Solicitante,
        FechaHoraSolicitud = solicitud.FechaHoraSolicitud,
        Resumen = solicitud.Resumen
    };
}
