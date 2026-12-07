using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Trabajadores;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Domain.Comun;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

/// <summary>
/// Endpoints de trabajadores y áreas de trabajo. Administrador y Asistente
/// consultan; solo el Administrador con escritura crea, edita o elimina.
/// </summary>
public static class TrabajadoresEndpoints
{
    private static readonly AuthorizationPolicy PoliticaLectura = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireRole("r_admin", "r_asistente")
        .Build();

    public static IEndpointRouteBuilder MapTrabajadoresEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/trabajadores");

        grupo.MapGet("", ListarTrabajadoresAsync)
            .RequireAuthorization(PoliticaLectura);
        grupo.MapGet("/{id:int}", ObtenerTrabajadorAsync)
            .RequireAuthorization(PoliticaLectura)
            .WithName("ObtenerTrabajador");
        grupo.MapPost("", CrearTrabajadorAsync)
            .RequireAuthorization(PoliticasRerum.PuedeGestionarCatalogos);
        grupo.MapPut("/{id:int}", ActualizarTrabajadorAsync)
            .RequireAuthorization(PoliticasRerum.PuedeGestionarCatalogos);

        RouteGroupBuilder areas = grupo.MapGroup("/areas");

        areas.MapGet("", ListarAreasAsync)
            .RequireAuthorization(PoliticaLectura);
        areas.MapGet("/{id:int}", ObtenerAreaAsync)
            .RequireAuthorization(PoliticaLectura)
            .WithName("ObtenerAreaTrabajo");
        areas.MapPost("", CrearAreaAsync)
            .RequireAuthorization(PoliticasRerum.PuedeGestionarCatalogos);
        areas.MapPut("/{id:int}", RenombrarAreaAsync)
            .RequireAuthorization(PoliticasRerum.PuedeGestionarCatalogos);
        areas.MapDelete("/{id:int}", EliminarAreaAsync)
            .RequireAuthorization(PoliticasRerum.PuedeGestionarCatalogos);

        return rutas;
    }

    private static async Task<IResult> ListarTrabajadoresAsync(
        string? buscar,
        int? idArea,
        bool? activo,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<TrabajadorDetalle> resultado = await servicio.ListarAsync(
                new FiltroTrabajadores(buscar, idArea, activo), cancellationToken).ConfigureAwait(false);
            return Results.Ok(resultado.Select(Mapear).ToArray());
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ObtenerTrabajadorAsync(
        int id,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            TrabajadorDetalle trabajador = await servicio.ObtenerAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Mapear(trabajador));
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> CrearTrabajadorAsync(
        GuardarTrabajadorRequest solicitud,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            TrabajadorDetalle creado = await servicio.CrearAsync(Convertir(solicitud), cancellationToken)
                .ConfigureAwait(false);
            return Results.CreatedAtRoute("ObtenerTrabajador", new { id = creado.Id }, Mapear(creado));
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ActualizarTrabajadorAsync(
        int id,
        GuardarTrabajadorRequest solicitud,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            TrabajadorDetalle actualizado = await servicio.ActualizarAsync(id, Convertir(solicitud), cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(Mapear(actualizado));
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ListarAreasAsync(
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<AreaTrabajoDetalle> resultado = await servicio.ListarAreasAsync(cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(resultado.Select(MapearArea).ToArray());
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ObtenerAreaAsync(
        int id,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            AreaTrabajoDetalle area = await servicio.ObtenerAreaAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(MapearArea(area));
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> CrearAreaAsync(
        GuardarAreaRequest solicitud,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            AreaTrabajoDetalle creada = await servicio.CrearAreaAsync(solicitud.Nombre, cancellationToken)
                .ConfigureAwait(false);
            return Results.CreatedAtRoute("ObtenerAreaTrabajo", new { id = creada.Id }, MapearArea(creada));
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> RenombrarAreaAsync(
        int id,
        GuardarAreaRequest solicitud,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            AreaTrabajoDetalle actualizada = await servicio.RenombrarAreaAsync(id, solicitud.Nombre, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(MapearArea(actualizada));
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> EliminarAreaAsync(
        int id,
        ITrabajadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            await servicio.EliminarAreaAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.NoContent();
        }
        catch (Exception ex) when (TraducirError(ex) is { } error)
        {
            return error;
        }
    }

    /// <summary>
    /// Convierte las excepciones conocidas en una respuesta JSON uniforme.
    /// Devuelve null para dejar pasar las excepciones inesperadas.
    /// </summary>
    private static IResult? TraducirError(Exception ex) => ex switch
    {
        TrabajadorNoEncontradoException => Error(StatusCodes.Status404NotFound, "trabajador_no_encontrado", "No se encontró el trabajador."),
        AreaTrabajoNoEncontradaException => Error(StatusCodes.Status404NotFound, "area_no_encontrada", "No se encontró el área."),
        TrabajadorDuplicadoException => Error(StatusCodes.Status409Conflict, "duplicado", "Ya existe un registro con esos datos."),
        ReglaTrabajadoresException => Error(StatusCodes.Status409Conflict, "regla_trabajadores", "La operación entra en conflicto con el estado actual."),
        TrabajadoresAccesoDenegadoException => Error(StatusCodes.Status403Forbidden, "acceso_denegado", "No tienes permiso para esta operación."),
        ReglaNegocioException => Error(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa los datos ingresados."),
        ArgumentException => Error(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa los datos ingresados."),
        DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation or Npgsql.PostgresErrorCodes.ForeignKeyViolation } } => Error(
            StatusCodes.Status409Conflict,
            "conflicto_datos",
            "La identificación o el nombre del área ya existe, o el área está en uso."),
        _ => null
    };

    private static GuardarTrabajador Convertir(GuardarTrabajadorRequest solicitud) => new(
        solicitud.IdAreaTrabajo,
        solicitud.Identificacion,
        solicitud.Nombres,
        solicitud.Contacto,
        solicitud.Activo);

    private static TrabajadorDto Mapear(TrabajadorDetalle trabajador) => new()
    {
        Id = trabajador.Id,
        IdAreaTrabajo = trabajador.IdAreaTrabajo,
        AreaTrabajo = trabajador.AreaTrabajo,
        Identificacion = trabajador.Identificacion,
        Nombres = trabajador.Nombres,
        Contacto = trabajador.Contacto,
        Activo = trabajador.Activo
    };

    private static AreaTrabajoDto MapearArea(AreaTrabajoDetalle area) => new()
    {
        Id = area.Id,
        Nombre = area.Nombre
    };

    private static IResult Error(int estado, string codigo, string mensaje)
        => ErroresOperaciones.Error(estado, codigo, mensaje);
}
