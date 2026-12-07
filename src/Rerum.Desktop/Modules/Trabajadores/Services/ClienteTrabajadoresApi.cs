using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Trabajadores.Services;

public sealed class ClienteTrabajadoresApi(HttpClient http) : IClienteTrabajadoresApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<TrabajadorDto>> ListarAsync(
        Uri urlServidor,
        string token,
        string? buscar,
        int? idAreaTrabajo,
        bool? activo,
        CancellationToken cancellationToken = default)
    {
        string query = string.Join('&', new[]
        {
            string.IsNullOrWhiteSpace(buscar) ? null : $"buscar={Uri.EscapeDataString(buscar.Trim())}",
            idAreaTrabajo is null ? null : $"idArea={idAreaTrabajo.Value}",
            activo is null ? null : $"activo={activo.Value.ToString().ToLowerInvariant()}"
        }.Where(valor => valor is not null));

        using HttpRequestMessage solicitud = CrearSolicitud(
            HttpMethod.Get,
            urlServidor,
            "trabajadores" + (query.Length == 0 ? string.Empty : $"?{query}"),
            token);
        using HttpResponseMessage respuesta = await EnviarAsync(solicitud, cancellationToken)
            .ConfigureAwait(false);
        await ValidarRespuestaAsync(respuesta, cancellationToken).ConfigureAwait(false);

        return await respuesta.Content.ReadFromJsonAsync<TrabajadorDto[]>(Json, cancellationToken)
                .ConfigureAwait(false)
            ?? [];
    }

    public async Task<IReadOnlyList<AreaTrabajoDto>> ListarAreasAsync(
        Uri urlServidor,
        string token,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage solicitud = CrearSolicitud(HttpMethod.Get, urlServidor, "trabajadores/areas", token);
        using HttpResponseMessage respuesta = await EnviarAsync(solicitud, cancellationToken)
            .ConfigureAwait(false);
        await ValidarRespuestaAsync(respuesta, cancellationToken).ConfigureAwait(false);

        return await respuesta.Content.ReadFromJsonAsync<AreaTrabajoDto[]>(Json, cancellationToken)
                .ConfigureAwait(false)
            ?? [];
    }

    public Task<TrabajadorDto> CrearAsync(
        Uri urlServidor,
        string token,
        GuardarTrabajadorRequest solicitud,
        CancellationToken cancellationToken = default)
        => EnviarObjetoAsync<TrabajadorDto>(
            HttpMethod.Post, urlServidor, "trabajadores", token, solicitud, cancellationToken);

    public Task<TrabajadorDto> ActualizarAsync(
        Uri urlServidor,
        string token,
        int idTrabajador,
        GuardarTrabajadorRequest solicitud,
        CancellationToken cancellationToken = default)
        => EnviarObjetoAsync<TrabajadorDto>(
            HttpMethod.Put, urlServidor, $"trabajadores/{idTrabajador}", token, solicitud, cancellationToken);

    private async Task<T> EnviarObjetoAsync<T>(
        HttpMethod metodo,
        Uri urlServidor,
        string ruta,
        string token,
        object contenido,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage solicitud = CrearSolicitud(metodo, urlServidor, ruta, token);
        solicitud.Content = JsonContent.Create(contenido, options: Json);
        using HttpResponseMessage respuesta = await EnviarAsync(solicitud, cancellationToken)
            .ConfigureAwait(false);
        await ValidarRespuestaAsync(respuesta, cancellationToken).ConfigureAwait(false);

        return await respuesta.Content.ReadFromJsonAsync<T>(Json, cancellationToken).ConfigureAwait(false)
            ?? throw new ApiClienteException(
                HttpStatusCode.BadGateway,
                "respuesta_invalida",
                "El servidor devolvió una respuesta vacía.");
    }

    private static HttpRequestMessage CrearSolicitud(HttpMethod metodo, Uri urlServidor, string ruta, string token)
    {
        ArgumentNullException.ThrowIfNull(urlServidor);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        string baseConBarra = urlServidor.ToString().TrimEnd('/') + "/";
        HttpRequestMessage solicitud = new(metodo, new Uri(new Uri(baseConBarra, UriKind.Absolute), ruta));
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return solicitud;
    }

    private async Task<HttpResponseMessage> EnviarAsync(
        HttpRequestMessage solicitud,
        CancellationToken cancellationToken)
    {
        try
        {
            return await http.SendAsync(solicitud, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiClienteException(
                HttpStatusCode.BadGateway,
                "sin_conexion",
                "No se pudo conectar con el servidor RERUM.",
                ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiClienteException(
                HttpStatusCode.RequestTimeout,
                "tiempo_agotado",
                "El servidor tardó demasiado en responder.",
                ex);
        }
    }

    private static async Task ValidarRespuestaAsync(
        HttpResponseMessage respuesta,
        CancellationToken cancellationToken)
    {
        if (respuesta.IsSuccessStatusCode)
        {
            return;
        }

        RespuestaError? error = null;
        try
        {
            error = await respuesta.Content.ReadFromJsonAsync<RespuestaError>(Json, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException)
        {
            // El estado HTTP basta para construir un mensaje seguro.
        }

        string codigo = error?.Codigo ?? respuesta.StatusCode.ToString();
        string mensaje = error?.Mensaje ?? respuesta.StatusCode switch
        {
            HttpStatusCode.Forbidden => "No tiene permiso para gestionar trabajadores.",
            HttpStatusCode.Conflict => "El trabajador no pudo guardarse por una regla o duplicidad.",
            HttpStatusCode.NotFound => "El trabajador o el área seleccionada ya no existe.",
            _ => "No se pudo completar la operación de trabajadores."
        };
        throw new ApiClienteException(respuesta.StatusCode, codigo, mensaje);
    }
}
