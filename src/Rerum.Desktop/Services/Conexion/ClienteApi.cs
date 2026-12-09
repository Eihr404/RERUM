using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Rerum.Contracts.Comun;

namespace Rerum.Desktop.Services.Conexion;

public sealed class ClienteApi : IDisposable
{
    private const string Salud = "/health";
    private const string Disponibilidad = "/health/ready";
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly TimeSpan _tiempoMaximo;

    public ClienteApi() : this(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        ConnectTimeout = TimeSpan.FromSeconds(4),
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    }, TimeSpan.FromSeconds(10))
    {
    }

    internal ClienteApi(HttpMessageHandler transporte, TimeSpan tiempoMaximo)
    {
        _http = new HttpClient(transporte) { Timeout = Timeout.InfiniteTimeSpan };
        _tiempoMaximo = tiempoMaximo;
    }

    public Task<ResultadoApi<T>> EnviarAsync<T>(
        ConfiguracionServidor servidor,
        HttpMethod metodo,
        string ruta,
        object? datos = null,
        AuthenticationHeaderValue? autorizacion = null,
        CancellationToken cancellationToken = default)
        => EnviarAsync<T>(servidor, metodo, ruta, datos, autorizacion, null, cancellationToken);

    internal Task<ResultadoApi<T>> EnviarAsync<T>(ConfiguracionServidor servidor, HttpMethod metodo,
        string ruta, object? datos, AuthenticationHeaderValue? autorizacion, TimeSpan? plazo,
        CancellationToken cancellationToken)
        => EjecutarAsync<T>(servidor, metodo, ruta, datos, autorizacion, comprobarSalud: false, cancellationToken, plazo);

    public async Task<ResultadoApi<byte[]>> DescargarAsync(ConfiguracionServidor servidor, string ruta,
        AuthenticationHeaderValue autorizacion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(servidor);
        cancellationToken.ThrowIfCancellationRequested();
        Uri baseUrl = servidor.DireccionBase;
        if (ruta is not { Length: > 0 } || ruta[0] != '/' || ruta.StartsWith("//", StringComparison.Ordinal)
            || ruta.Contains('\\') || !Uri.TryCreate(baseUrl, ruta, out Uri? destino) || destino.Fragment.Length != 0
            || !string.Equals(destino.GetLeftPart(UriPartial.Authority), baseUrl.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)
            || baseUrl.Scheme != Uri.UriSchemeHttps)
        {
            return new(EstadoRespuestaApi.ConfiguracionInvalida);
        }

        using var solicitud = new HttpRequestMessage(HttpMethod.Get, destino);
        solicitud.Headers.Authorization = autorizacion;
        using var tiempo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        tiempo.CancelAfter(_tiempoMaximo);
        try
        {
            using HttpResponseMessage respuesta = await _http.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, tiempo.Token).ConfigureAwait(false);
            if (!respuesta.IsSuccessStatusCode)
            {
                RespuestaError? error = null;
                if (respuesta.Content.Headers.ContentType?.MediaType is "application/json" or "application/problem+json")
                {
                    try { error = await respuesta.Content.ReadFromJsonAsync<RespuestaError>(Opciones, tiempo.Token).ConfigureAwait(false); }
                    catch (JsonException) { }
                }
                return new(EstadoRespuestaApi.ErrorHttp, respuesta.StatusCode, Error: error);
            }

            const int limiteBytes = 25 * 1024 * 1024;
            if (respuesta.Content.Headers.ContentLength is > limiteBytes)
            {
                return new(EstadoRespuestaApi.RespuestaInvalida, respuesta.StatusCode);
            }

            await using Stream entrada = await respuesta.Content.ReadAsStreamAsync(tiempo.Token).ConfigureAwait(false);
            using var salida = new MemoryStream();
            byte[] bloque = new byte[81920];
            int leidos;
            while ((leidos = await entrada.ReadAsync(bloque, tiempo.Token).ConfigureAwait(false)) > 0)
            {
                if (salida.Length + leidos > limiteBytes)
                {
                    return new(EstadoRespuestaApi.RespuestaInvalida, respuesta.StatusCode);
                }
                await salida.WriteAsync(bloque.AsMemory(0, leidos), tiempo.Token).ConfigureAwait(false);
            }
            return new(EstadoRespuestaApi.Correcta, respuesta.StatusCode, salida.ToArray());
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            return new(EstadoRespuestaApi.IdentidadNoConfiable);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return new(EstadoRespuestaApi.Inaccesible);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(EstadoRespuestaApi.TiempoAgotado);
        }
    }

    internal Task<ResultadoApi<InformeSalud>> ConsultarSaludAsync(
        ConfiguracionServidor servidor, bool comprobarDisponibilidad, CancellationToken cancellationToken)
        => EjecutarAsync<InformeSalud>(servidor, HttpMethod.Get, comprobarDisponibilidad ? Disponibilidad : Salud,
            null, null, comprobarSalud: true, cancellationToken);

    private async Task<ResultadoApi<T>> EjecutarAsync<T>(
        ConfiguracionServidor servidor,
        HttpMethod metodo,
        string ruta,
        object? datos,
        AuthenticationHeaderValue? autorizacion,
        bool comprobarSalud,
        CancellationToken cancellationToken,
        TimeSpan? plazo = null)
    {
        ArgumentNullException.ThrowIfNull(servidor);
        ArgumentNullException.ThrowIfNull(metodo);
        cancellationToken.ThrowIfCancellationRequested();

        Uri baseUrl = servidor.DireccionBase;
        if (ruta is not { Length: > 0 } || ruta[0] != '/'
            || ruta.StartsWith("//", StringComparison.Ordinal) || ruta.Contains('\\')
            || !Uri.TryCreate(baseUrl, ruta, out Uri? destino) || destino.Fragment.Length != 0
            || !string.Equals(destino.GetLeftPart(UriPartial.Authority), baseUrl.GetLeftPart(UriPartial.Authority),
                StringComparison.OrdinalIgnoreCase)
            || (baseUrl.Scheme != Uri.UriSchemeHttps && !comprobarSalud))
        {
            return new(EstadoRespuestaApi.ConfiguracionInvalida);
        }

        using var solicitud = new HttpRequestMessage(metodo, destino);
        solicitud.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        solicitud.Headers.Authorization = autorizacion;
        if (datos is not null)
        {
            solicitud.Content = datos is HttpContent contenido
                ? contenido
                : JsonContent.Create(datos, datos.GetType(), options: Opciones);
        }

        using var tiempo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        tiempo.CancelAfter(plazo ?? _tiempoMaximo);
        try
        {
            using HttpResponseMessage respuesta = await _http.SendAsync(solicitud, HttpCompletionOption.ResponseHeadersRead, tiempo.Token)
                .ConfigureAwait(false);
            HttpStatusCode codigo = respuesta.StatusCode;
            bool informeNoDisponible = comprobarSalud && ruta == Disponibilidad && codigo == HttpStatusCode.ServiceUnavailable;
            if (!respuesta.IsSuccessStatusCode && !informeNoDisponible)
            {
                RespuestaError? error = null;
                if (respuesta.Content.Headers.ContentType?.MediaType is "application/json" or "application/problem+json")
                {
                    try
                    {
                        error = await respuesta.Content.ReadFromJsonAsync<RespuestaError>(Opciones, tiempo.Token)
                            .ConfigureAwait(false);
                    }
                    catch (JsonException)
                    {
                        // El código HTTP se conserva si el cuerpo remoto no respeta el contrato.
                    }
                }

                return new(EstadoRespuestaApi.ErrorHttp, codigo, Error: error);
            }

            if (codigo == HttpStatusCode.NoContent)
            {
                return new(EstadoRespuestaApi.Correcta, codigo);
            }

            string? tipo = respuesta.Content.Headers.ContentType?.MediaType;
            if (tipo is null || (!tipo.Equals("application/json", StringComparison.OrdinalIgnoreCase)
                && !tipo.EndsWith("+json", StringComparison.OrdinalIgnoreCase)))
            {
                return new(EstadoRespuestaApi.RespuestaInvalida, codigo);
            }

            try
            {
                T? contenido = await respuesta.Content.ReadFromJsonAsync<T>(Opciones, tiempo.Token).ConfigureAwait(false);
                return contenido is null
                    ? new(EstadoRespuestaApi.RespuestaInvalida, codigo)
                    : new(informeNoDisponible ? EstadoRespuestaApi.ErrorHttp : EstadoRespuestaApi.Correcta, codigo, contenido);
            }
            catch (JsonException)
            {
                return new(EstadoRespuestaApi.RespuestaInvalida, codigo);
            }
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            return new(EstadoRespuestaApi.IdentidadNoConfiable);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return new(EstadoRespuestaApi.Inaccesible);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(EstadoRespuestaApi.TiempoAgotado);
        }
    }

    public void Dispose() => _http.Dispose();

    internal sealed record InformeSalud(string? Status, Dictionary<string, string>? Checks);
}
