using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Operaciones;
using Rerum.Contracts.Comun;
using Rerum.Domain.Comun;

namespace Rerum.Server.Endpoints;

internal static class ErroresOperaciones
{
    public static IResult? Traducir(Exception ex) => ex switch
    {
        RecursoNoEncontradoException => Error(StatusCodes.Status404NotFound, "no_encontrado", ex.Message),
        SolicitudAprobacionNoEncontradaException => Error(
            StatusCodes.Status404NotFound,
            "solicitud_no_encontrada",
            ex.Message),
        AccesoOperacionDenegadoException => Error(StatusCodes.Status403Forbidden, "acceso_denegado", ex.Message),
        ConflictoOperacionException => Error(StatusCodes.Status409Conflict, "conflicto", ex.Message),
        ReglaNegocioException => Error(StatusCodes.Status409Conflict, "regla_negocio", ex.Message),
        ArgumentException => Error(StatusCodes.Status400BadRequest, "datos_invalidos", ex.Message),
        DbUpdateException => Error(
            StatusCodes.Status409Conflict,
            "conflicto_datos",
            "Otro usuario modificó los mismos datos. Vuelva a consultar e intente de nuevo."),
        _ => null
    };

    public static IResult Error(int estado, string codigo, string mensaje)
        => Results.Json(new RespuestaError { Codigo = codigo, Mensaje = mensaje }, statusCode: estado);
}
