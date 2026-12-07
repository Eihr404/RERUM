using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Bajas;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Bajas;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

public static class BajasEndpoints
{
    private static readonly AuthorizationPolicy PoliticaLectura = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireRole("r_admin", "r_asistente")
        .Build();

    public static IEndpointRouteBuilder MapBajasEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/bajas");

        grupo.MapGet("", ListarAsync)
            .RequireAuthorization(PoliticaLectura);
        grupo.MapGet("/{id:int}", ObtenerAsync)
            .RequireAuthorization(PoliticaLectura)
            .WithName("ObtenerBaja");
        grupo.MapPost("", CrearAsync)
            .RequireAuthorization(PoliticasRerum.PuedeDarBaja);
        grupo.MapPost("/{id:int}/aprobar", AprobarAsync)
            .RequireAuthorization(PoliticasRerum.PuedeAprobar);
        grupo.MapPost("/{id:int}/rechazar", RechazarAsync)
            .RequireAuthorization(PoliticasRerum.PuedeAprobar);

        return rutas;
    }

    private static async Task<IResult> ListarAsync(
        string? tipo,
        string? texto,
        DateOnly? desde,
        DateOnly? hasta,
        int? idAdmin,
        string? estadoAprobacion,
        IBajasService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<BajaResultado> resultado = await servicio.ListarAsync(
                new FiltroBajas(tipo, texto, desde, hasta, idAdmin, estadoAprobacion),
                cancellationToken).ConfigureAwait(false);
            return Results.Ok(resultado.Select(Mapear).ToArray());
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        IBajasService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            BajaResultado baja = await servicio.ObtenerAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Mapear(baja));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> CrearAsync(
        CrearBajaRequest solicitud,
        IBajasService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            BajaResultado creada = await servicio.CrearAsync(
                new SolicitudBaja(
                    solicitud.CodigoBarras ?? string.Empty,
                    solicitud.Tipo,
                    solicitud.Motivo,
                    solicitud.Justificacion),
                cancellationToken).ConfigureAwait(false);
            return Results.CreatedAtRoute("ObtenerBaja", new { id = creada.Id }, Mapear(creada));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> AprobarAsync(
        int id,
        IAprobacionesService aprobaciones,
        IBajasService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Baja, id, true, null, cancellationToken)
                .ConfigureAwait(false);
            BajaResultado baja = await servicio.ObtenerAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Mapear(baja));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> RechazarAsync(
        int id,
        MotivoRechazoRequest? solicitud,
        IAprobacionesService aprobaciones,
        IBajasService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Baja, id, false, solicitud?.Motivo, cancellationToken)
                .ConfigureAwait(false);
            BajaResultado baja = await servicio.ObtenerAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Mapear(baja));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static BajaDto Mapear(BajaResultado baja) => new()
    {
        Id = baja.Id,
        IdAdmin = baja.IdAdmin,
        Admin = baja.Admin,
        CodigoBarras = baja.CodigoBarras,
        CodigoBarrasSnapshot = baja.CodigoBarrasSnapshot,
        NombreProductoSnapshot = baja.NombreProductoSnapshot,
        FechaRegistroProducto = baja.FechaRegistroProducto,
        Motivo = baja.Motivo,
        Justificacion = baja.Justificacion,
        FechaBaja = baja.FechaBaja,
        Tipo = baja.Tipo,
        IdAutoriza = baja.IdAutoriza,
        Autoriza = baja.Autoriza,
        EstadoAprobacion = baja.EstadoAprobacion,
        FechaHoraSolicitud = baja.FechaHoraSolicitud,
        FechaHoraAutorizacion = baja.FechaHoraAutorizacion,
        MotivoRechazo = baja.MotivoRechazo
    };
}
