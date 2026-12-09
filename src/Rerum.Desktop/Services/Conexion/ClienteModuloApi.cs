using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Rerum.Desktop.Services.Conexion;

internal sealed record ContextoModulo(ClienteModuloApi Cliente, IAlmacenSesion Sesion, IGestorSesionCliente? GestorSesion = null);

internal sealed class ClienteModuloApi(
    ClienteApi cliente, Func<Uri, CancellationToken>? tokenDestino = null,
    IAlmacenSesion? sesion = null, IGestorSesionCliente? gestor = null)
{
    public async Task<T?> EnviarAsync<T>(HttpMethod metodo, Uri origen, string ruta, string token,
        object? datos, CancellationToken cancellationToken, TimeSpan? plazo = null)
    {
        if (!ConfiguracionServidor.IntentarDesdeHttps(origen.AbsoluteUri, out var destino))
        {
            throw new ApiClienteException(HttpStatusCode.BadRequest, "https_requerido", "La operación requiere un servidor HTTPS.");
        }

        using var vigencia = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
            tokenDestino?.Invoke(origen) ?? CancellationToken.None);
        if (sesion is not null && (sesion.Token != token || sesion.UrlServidor != destino.DireccionBase))
        {
            throw new OperationCanceledException("La sesión ya no corresponde a este servidor.");
        }

        var respuesta = await cliente.EnviarAsync<T>(destino, metodo, ruta, datos, new("Bearer", token), plazo, vigencia.Token);
        vigencia.Token.ThrowIfCancellationRequested();
        if (sesion is not null && sesion.Token != token)
        {
            throw new OperationCanceledException("La sesión anterior finalizó.");
        }

        if (respuesta.Estado == EstadoRespuestaApi.Correcta)
        {
            return respuesta.Datos;
        }

        if (respuesta.CodigoHttp == HttpStatusCode.Unauthorized)
        {
            gestor?.ManejarNoAutenticado();
        }

        throw new ApiClienteException(respuesta.CodigoHttp ?? HttpStatusCode.ServiceUnavailable,
            respuesta.Error?.Codigo ?? respuesta.Estado.ToString(),
            respuesta.Error?.Traza is { Length: > 0 } traza ? $"{respuesta.Mensaje} Referencia: {traza}" : respuesta.Mensaje,
            errores: respuesta.Error?.Errores);
    }

    public async Task<byte[]> DescargarAsync(Uri origen, string ruta, string token, CancellationToken cancellationToken)
    {
        if (!ConfiguracionServidor.IntentarDesdeHttps(origen.AbsoluteUri, out var destino))
        {
            throw new ApiClienteException(HttpStatusCode.BadRequest, "https_requerido", "La operación requiere un servidor HTTPS.");
        }
        using var vigencia = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
            tokenDestino?.Invoke(origen) ?? CancellationToken.None);
        if (sesion is not null && (sesion.Token != token || sesion.UrlServidor != destino.DireccionBase))
        {
            throw new OperationCanceledException("La sesión ya no corresponde a este servidor.");
        }
        ResultadoApi<byte[]> respuesta = await cliente.DescargarAsync(destino, ruta,
            new AuthenticationHeaderValue("Bearer", token), vigencia.Token).ConfigureAwait(false);
        vigencia.Token.ThrowIfCancellationRequested();
        if (sesion is not null && sesion.Token != token)
        {
            throw new OperationCanceledException("La sesión anterior finalizó.");
        }
        if (respuesta.Estado == EstadoRespuestaApi.Correcta && respuesta.Datos is { } bytes)
        {
            return bytes;
        }
        if (respuesta.CodigoHttp == HttpStatusCode.Unauthorized)
        {
            gestor?.ManejarNoAutenticado();
        }
        throw new ApiClienteException(respuesta.CodigoHttp ?? HttpStatusCode.ServiceUnavailable,
            respuesta.Error?.Codigo ?? respuesta.Estado.ToString(), respuesta.Error?.Mensaje ?? respuesta.Mensaje,
            respuesta.Error?.Errores);
    }
}
