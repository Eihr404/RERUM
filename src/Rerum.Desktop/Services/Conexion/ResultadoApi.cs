using System.Net;
using Rerum.Contracts.Comun;

namespace Rerum.Desktop.Services.Conexion;

public enum EstadoRespuestaApi
{
    Correcta,
    ConfiguracionInvalida,
    IdentidadNoConfiable,
    Inaccesible,
    TiempoAgotado,
    ErrorHttp,
    RespuestaInvalida
}

public sealed record ResultadoApi<T>(EstadoRespuestaApi Estado, HttpStatusCode? CodigoHttp = null, T? Datos = default,
    RespuestaError? Error = null)
{
    public string Mensaje => Estado switch
    {
        EstadoRespuestaApi.Correcta => "Respuesta recibida.",
        EstadoRespuestaApi.ConfiguracionInvalida => "La dirección o el protocolo no está permitido.",
        EstadoRespuestaApi.IdentidadNoConfiable => "No se pudo validar la identidad del servidor.",
        EstadoRespuestaApi.Inaccesible => "No se pudo conectar con el servidor.",
        EstadoRespuestaApi.TiempoAgotado => "El servidor tardó demasiado en responder.",
        EstadoRespuestaApi.RespuestaInvalida => "El servidor devolvió una respuesta inesperada.",
        _ when !string.IsNullOrWhiteSpace(Error?.Mensaje) => Error.Mensaje,
        _ => CodigoHttp switch
        {
            HttpStatusCode.BadRequest => "Revisa los datos de la solicitud.",
            HttpStatusCode.Unauthorized => "La solicitud requiere una sesión válida.",
            HttpStatusCode.Forbidden => "No tienes permiso para esta operación.",
            HttpStatusCode.NotFound => "El recurso no está disponible.",
            HttpStatusCode.Conflict => "La solicitud entra en conflicto con el estado actual.",
            HttpStatusCode.TooManyRequests => "Hay demasiadas solicitudes. Intenta más tarde.",
            HttpStatusCode.ServiceUnavailable => "El servicio no está disponible en este momento.",
            _ => "El servidor no pudo completar la solicitud."
        }
    };
}
