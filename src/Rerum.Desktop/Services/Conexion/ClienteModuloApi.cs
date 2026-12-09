using System.Net;
using System.Net.Http;

namespace Rerum.Desktop.Services.Conexion;

internal sealed record ContextoModulo(ClienteModuloApi Cliente, IAlmacenSesion Sesion, IGestorSesionCliente? GestorSesion = null);

internal sealed class ClienteModuloApi(
    ClienteApi cliente, Func<Uri, CancellationToken>? tokenDestino = null,
    IAlmacenSesion? sesion = null, IGestorSesionCliente? gestor = null)
{
    public async Task<T?> EnviarAsync<T>(HttpMethod metodo, Uri origen, string ruta, string token,
        object? datos, CancellationToken cancellationToken)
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

        var respuesta = await cliente.EnviarAsync<T>(destino, metodo, ruta, datos, new("Bearer", token), vigencia.Token);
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
}
