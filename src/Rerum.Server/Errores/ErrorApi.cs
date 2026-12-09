using Microsoft.AspNetCore.Diagnostics;
using Npgsql;
using Rerum.Contracts.Comun;

namespace Rerum.Server.Errores;

internal static class ErrorApi
{
    internal const string Encabezado = "X-Correlation-ID";

    public static IResult Resultado(int estado, string codigo, string mensaje,
        IReadOnlyDictionary<string, string[]>? errores = null)
        => new ResultadoError(estado, codigo, mensaje, errores);

    public static IResult Estado(int estado)
    {
        var (codigo, mensaje) = estado switch
        {
            400 => ("datos_invalidos", "La solicitud contiene datos inválidos."),
            401 => ("no_autenticado", "La solicitud requiere una sesión válida."),
            403 => ("permiso_denegado", "No tienes permiso para esta operación."),
            404 => ("no_encontrado", "El recurso no está disponible."),
            405 => ("metodo_no_permitido", "El método no está permitido para este recurso."),
            409 => ("conflicto", "La solicitud entra en conflicto con el estado actual."),
            413 => ("solicitud_demasiado_grande", "La solicitud supera el tamaño permitido."),
            415 => ("formato_no_admitido", "El formato de la solicitud no es compatible."),
            429 => ("limite_solicitudes", "Hay demasiadas solicitudes. Intenta más tarde."),
            503 => ("dependencia_no_disponible", "El servicio no está disponible en este momento."),
            _ => ("error_interno", "El servidor no pudo completar la solicitud.")
        };
        return Resultado(estado, codigo, mensaje);
    }

    public static Task EscribirAsync(HttpContext contexto, int estado, string codigo, string mensaje,
        IReadOnlyDictionary<string, string[]>? errores = null)
    {
        contexto.Response.StatusCode = estado;
        return contexto.Response.WriteAsJsonAsync(new RespuestaError
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Estado = estado,
            Traza = contexto.TraceIdentifier,
            Errores = errores ?? new Dictionary<string, string[]>()
        }, cancellationToken: contexto.RequestAborted);
    }

    private sealed record ResultadoError(int Estado, string Codigo, string Mensaje,
        IReadOnlyDictionary<string, string[]>? Errores) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext) => EscribirAsync(httpContext, Estado, Codigo, Mensaje, Errores);
    }
}

internal sealed partial class ManejadorErrorApi(ILogger<ManejadorErrorApi> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int estado = exception switch
        {
            BadHttpRequestException invalida when invalida.StatusCode is >= 400 and < 500 => invalida.StatusCode,
            NpgsqlException { IsTransient: true } => 503,
            Microsoft.EntityFrameworkCore.DbUpdateException { InnerException: NpgsqlException { IsTransient: true } } => 503,
            _ => 500
        };
        if (estado >= 500)
        {
            var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;
            RegistrarFallo(logger, httpContext.TraceIdentifier, exception.GetType().Name,
                postgres?.SqlState, postgres?.TableName, postgres?.ColumnName, postgres?.ConstraintName,
                ObjetoPermisoDenegado(postgres));
        }

        await ErrorApi.Estado(estado).ExecuteAsync(httpContext).ConfigureAwait(false);
        return true;
    }

    [LoggerMessage(EventId = 5101, Level = LogLevel.Error,
        Message = "Fallo de API. Correlacion={Correlacion} Tipo={Tipo} SqlState={SqlState} Tabla={Tabla} Columna={Columna} Restriccion={Restriccion} ObjetoPermiso={ObjetoPermiso}")]
    private static partial void RegistrarFallo(ILogger logger, string correlacion, string tipo, string? sqlState,
        string? tabla, string? columna, string? restriccion, string? objetoPermiso);

    private static string? ObjetoPermisoDenegado(PostgresException? error)
    {
        const string prefijo = "permission denied for ";
        if (error?.SqlState != PostgresErrorCodes.InsufficientPrivilege
            || !error.MessageText.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string objeto = error.MessageText[prefijo.Length..].Trim();
        return objeto.Length is > 0 and <= 120
            && objeto.All(caracter => char.IsAsciiLetterOrDigit(caracter) || caracter is '_' or '"' or '.' or ' ')
                ? objeto
                : null;
    }
}
