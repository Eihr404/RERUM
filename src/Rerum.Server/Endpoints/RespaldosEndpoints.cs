using Microsoft.AspNetCore.Http;
using Rerum.Application.Respaldos;
using Rerum.Contracts.Respaldos;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

public static class RespaldosEndpoints
{
    public static IEndpointRouteBuilder MapRespaldosEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/respaldos")
            .RequireAuthorization(PoliticasRerum.PuedeGestionarRespaldos);

        grupo.MapGet("", ListarAsync);
        grupo.MapPost("", GenerarAsync);
        grupo.MapPost("/{id:int}/verificar", VerificarAsync);
        grupo.MapPost("/{id:int}/restaurar-prueba", RestaurarEnPruebaAsync);
        grupo.MapPost("/{id:int}/restaurar", RestaurarSobreVigenteAsync);

        return rutas;
    }

    private static async Task<IResult> ListarAsync(
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<RespaldoResultado> respaldos = await servicio.ListarAsync(cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(respaldos.Select(Mapear).ToArray());
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> GenerarAsync(
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            RespaldoResultado respaldo = await servicio.GenerarAsync(cancellationToken).ConfigureAwait(false);
            return Results.Created($"/respaldos/{respaldo.Id}", Mapear(respaldo));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> VerificarAsync(
        int id,
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            VerificacionRespaldoResultado resultado = await servicio.VerificarAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new VerificacionRespaldoDto
            {
                Respaldo = Mapear(resultado.Respaldo),
                Valido = resultado.Valido,
                Mensaje = resultado.Mensaje
            });
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> RestaurarEnPruebaAsync(
        int id,
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            ResultadoRestauracionPrueba resultado = await servicio.RestaurarEnPruebaAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new RestauracionPruebaDto
            {
                IdRespaldo = id,
                Exitosa = resultado.Exitoso,
                BaseDatos = resultado.BaseDatos,
                TablasRestauradas = resultado.TablasRestauradas,
                Mensaje = resultado.Mensaje
            });
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> RestaurarSobreVigenteAsync(
        int id,
        RestaurarRespaldoRequest solicitud,
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            RestauracionVigenteResultado resultado = await servicio
                .RestaurarSobreVigenteAsync(id, solicitud.Confirmacion, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new RestauracionVigenteDto
            {
                Restaurado = Mapear(resultado.Restaurado),
                RespaldoPrevio = Mapear(resultado.RespaldoPrevio),
                Mensaje = resultado.Mensaje
            });
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static RespaldoDto Mapear(RespaldoResultado respaldo) => new()
    {
        Id = respaldo.Id,
        Numero = respaldo.Numero,
        NombreArchivo = respaldo.NombreArchivo,
        Ruta = respaldo.Ruta,
        FechaHora = respaldo.FechaHora,
        TamanoBytes = respaldo.TamanoBytes,
        IdAdmin = respaldo.IdAdmin,
        Admin = respaldo.Admin,
        Verificado = respaldo.Verificado
    };
}
