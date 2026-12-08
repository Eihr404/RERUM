using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Compras;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

internal static class ErroresOperaciones
{
    public static IResult? Traducir(Exception ex) => ex switch
    {
        RecursoNoEncontradoException => Error(StatusCodes.Status404NotFound, "no_encontrado", MensajeSeguro("RecursoNoEncontradoException")),
        SolicitudAprobacionNoEncontradaException => Error(
            StatusCodes.Status404NotFound,
            "solicitud_no_encontrada",
            "La solicitud de aprobación no existe."),
        AccesoOperacionDenegadoException => Error(StatusCodes.Status403Forbidden, "acceso_denegado", MensajeSeguro("AccesoOperacionDenegadoException")),
        ControlExistenciasCompraException error => Error(StatusCodes.Status409Conflict, error.Codigo, error.Message),
        ConflictoOperacionException { Codigo: "baja_fisica_no_permitida" } error =>
            Error(StatusCodes.Status409Conflict, "baja_fisica_no_permitida", error.Message),
        ConflictoOperacionException { Codigo: "reposicion_movimientos_retirada" } error =>
            Error(StatusCodes.Status409Conflict, "reposicion_movimientos_retirada", error.Message),
        ConflictoOperacionException => Error(StatusCodes.Status409Conflict, "conflicto", MensajeSeguro("ConflictoOperacionException")),
        ReglaNegocioException => Error(StatusCodes.Status409Conflict, "regla_negocio", MensajeSeguro("ReglaNegocioException")),
        ArgumentException => Error(StatusCodes.Status400BadRequest, "datos_invalidos", MensajeSeguro("ArgumentException")),
        DbUpdateConcurrencyException => Error(
            StatusCodes.Status409Conflict,
            "conflicto_datos",
            "Otro usuario modificó los mismos datos. Vuelva a consultar e intente de nuevo."),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation } } =>
            Error(StatusCodes.Status409Conflict, "conflicto_datos", "Los datos están duplicados o vinculados a otros registros."),
        _ => null
    };

    private static string MensajeSeguro(string tipo) => tipo switch
    {
        nameof(RecursoNoEncontradoException) => "El recurso no existe.",
        nameof(AccesoOperacionDenegadoException) => "No tienes permiso para esta operación.",
        nameof(ArgumentException) => "Revisa los datos de la solicitud.",
        _ => "La operación entra en conflicto con las reglas o el estado actual."
    };


    public static IResult Error(int estado, string codigo, string mensaje)
        => ErrorApi.Resultado(estado, codigo, mensaje);
}
