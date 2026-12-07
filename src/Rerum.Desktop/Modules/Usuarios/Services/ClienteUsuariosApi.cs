using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Usuarios.Services;

public sealed class ClienteUsuariosApi(HttpClient http) : IClienteUsuariosApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(
        Uri urlServidor,
        string token,
        string? nombre,
        string? rol,
        bool? activo,
        CancellationToken cancellationToken = default)
    {
        string query = string.Join('&', new[]
        {
            string.IsNullOrWhiteSpace(nombre) ? null : $"nombre={Uri.EscapeDataString(nombre.Trim())}",
            string.IsNullOrWhiteSpace(rol) ? null : $"rol={Uri.EscapeDataString(rol)}",
            activo is null ? null : $"activo={activo.Value.ToString().ToLowerInvariant()}"
        }.Where(valor => valor is not null));

        using HttpRequestMessage solicitud = CrearSolicitud(
            HttpMethod.Get,
            urlServidor,
            "usuarios" + (query.Length == 0 ? string.Empty : $"?{query}"),
            token);
        using HttpResponseMessage respuesta = await EnviarAsync(solicitud, cancellationToken)
            .ConfigureAwait(false);
        await ValidarRespuestaAsync(respuesta, cancellationToken).ConfigureAwait(false);

        return await respuesta.Content.ReadFromJsonAsync<UsuarioDto[]>(Json, cancellationToken)
                .ConfigureAwait(false)
            ?? [];
    }

    public async Task<UsuarioDto> CrearAsync(
        Uri urlServidor,
        string token,
        CrearUsuarioRequest solicitud,
        CancellationToken cancellationToken = default)
        => await EnviarObjetoAsync<UsuarioDto>(
            HttpMethod.Post, urlServidor, "usuarios", token, solicitud, cancellationToken).ConfigureAwait(false);

    public async Task<UsuarioDto> ActualizarAsync(
        Uri urlServidor,
        string token,
        int idUsuario,
        ActualizarUsuarioRequest solicitud,
        CancellationToken cancellationToken = default)
        => await EnviarObjetoAsync<UsuarioDto>(
            HttpMethod.Put, urlServidor, $"usuarios/{idUsuario}", token, solicitud, cancellationToken).ConfigureAwait(false);

    public async Task RestablecerPasswordAsync(
        Uri urlServidor,
        string token,
        int idUsuario,
        RestablecerPasswordUsuarioRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage mensaje = CrearSolicitud(
            HttpMethod.Post,
            urlServidor,
            $"usuarios/{idUsuario}/restablecer-password",
            token);
        mensaje.Content = JsonContent.Create(solicitud, options: Json);
        using HttpResponseMessage respuesta = await EnviarAsync(mensaje, cancellationToken)
            .ConfigureAwait(false);
        await ValidarRespuestaAsync(respuesta, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T> EnviarObjetoAsync<T>(
        HttpMethod metodo,
        Uri urlServidor,
        string ruta,
        string token,
        object contenido,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage mensaje = CrearSolicitud(metodo, urlServidor, ruta, token);
        mensaje.Content = JsonContent.Create(contenido, options: Json);
        using HttpResponseMessage respuesta = await EnviarAsync(mensaje, cancellationToken)
            .ConfigureAwait(false);
        await ValidarRespuestaAsync(respuesta, cancellationToken).ConfigureAwait(false);

        return await respuesta.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new ApiClienteException(HttpStatusCode.BadGateway, "respuesta_invalida", "El servidor devolvió una respuesta vacía.");
    }

    private static HttpRequestMessage CrearSolicitud(
        HttpMethod metodo,
        Uri urlServidor,
        string ruta,
        string token)
    {
        ArgumentNullException.ThrowIfNull(urlServidor);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        string baseConBarra = urlServidor.ToString().TrimEnd('/') + "/";
        Uri uri = new(new Uri(baseConBarra, UriKind.Absolute), ruta);
        HttpRequestMessage solicitud = new(metodo, uri);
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
            // El estado HTTP basta para generar un mensaje seguro.
        }

        string codigo = error?.Codigo ?? respuesta.StatusCode.ToString();
        string mensaje = error?.Mensaje ?? respuesta.StatusCode switch
        {
            HttpStatusCode.Forbidden => "No tiene permiso para gestionar usuarios.",
            HttpStatusCode.Conflict => "La cuenta no pudo guardarse por una regla de seguridad o duplicidad.",
            HttpStatusCode.NotFound => "La cuenta ya no existe.",
            _ => "No se pudo completar la operación de usuarios."
        };
        throw new ApiClienteException(respuesta.StatusCode, codigo, mensaje);
    }
}
