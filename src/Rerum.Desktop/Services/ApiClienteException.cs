using System.Net;

namespace Rerum.Desktop.Services;

/// <summary>Error devuelto por la API de RERUM o por un fallo de comunicación controlado.</summary>
public sealed class ApiClienteException : Exception
{
    public ApiClienteException()
    {
    }

    public ApiClienteException(string message)
        : base(message)
    {
    }

    public ApiClienteException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ApiClienteException(HttpStatusCode estadoHttp, string codigo, string mensaje, IReadOnlyDictionary<string, string[]>? errores = null)
        : base(mensaje)
    {
        EstadoHttp = estadoHttp;
        Codigo = codigo;
        Errores = errores ?? new Dictionary<string, string[]>();
    }

    public ApiClienteException(
        HttpStatusCode estadoHttp,
        string codigo,
        string mensaje,
        Exception innerException)
        : base(mensaje, innerException)
    {
        EstadoHttp = estadoHttp;
        Codigo = codigo;
    }

    public HttpStatusCode EstadoHttp { get; }

    public string Codigo { get; } = string.Empty;
    public IReadOnlyDictionary<string, string[]> Errores { get; } = new Dictionary<string, string[]>();
}
