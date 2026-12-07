using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Services;

/// <summary>Implementación HTTP de <see cref="IClienteAutenticacionApi"/>.</summary>
public sealed class ClienteAutenticacionApi : IClienteAutenticacionApi
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;

    public ClienteAutenticacionApi(HttpClient http)
    {
        ArgumentNullException.ThrowIfNull(http);

        _http = http;
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
        {
            string equipo = SanitizarTokenUserAgent(Environment.MachineName);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd($"RerumDesktop/1.0 ({equipo})");
        }
    }

    public async Task<bool> VerificarServidorAsync(
        Uri urlServidor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urlServidor);

        try
        {
            using HttpResponseMessage respuesta = await _http
                .GetAsync(ConstruirUri(urlServidor, "health"), cancellationToken)
                .ConfigureAwait(false);

            if (!respuesta.IsSuccessStatusCode)
            {
                return false;
            }

            await using var flujo = await respuesta.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);
            using JsonDocument documento = await JsonDocument
                .ParseAsync(flujo, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            JsonElement raiz = documento.RootElement;
            return raiz.ValueKind == JsonValueKind.Object
                && raiz.TryGetProperty("status", out JsonElement status)
                && string.Equals(status.GetString(), "ok", StringComparison.OrdinalIgnoreCase)
                && raiz.TryGetProperty("checks", out JsonElement checks)
                && checks.ValueKind == JsonValueKind.Object;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return false;
        }
    }

    public async Task<LoginResponse> IniciarSesionAsync(
        Uri urlServidor,
        LoginRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urlServidor);
        ArgumentNullException.ThrowIfNull(solicitud);

        using HttpResponseMessage respuesta = await EnviarAsync(
                HttpMethod.Post,
                ConstruirUri(urlServidor, "auth/login"),
                contenido: JsonContent.Create(solicitud, options: OpcionesJson),
                token: null,
                cancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.IsSuccessStatusCode)
        {
            throw await ConstruirExcepcionAsync(respuesta, cancellationToken).ConfigureAwait(false);
        }

        LoginResponse? resultado = await respuesta.Content
            .ReadFromJsonAsync<LoginResponse>(OpcionesJson, cancellationToken)
            .ConfigureAwait(false);

        if (resultado is null || string.IsNullOrWhiteSpace(resultado.Token))
        {
            throw new ApiClienteException(
                HttpStatusCode.BadGateway,
                "respuesta_invalida",
                "El servidor devolvió una respuesta de inicio de sesión incompleta.");
        }

        return resultado;
    }

    public async Task<UsuarioDto> ObtenerSesionActualAsync(
        Uri urlServidor,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urlServidor);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        using HttpResponseMessage respuesta = await EnviarAsync(
                HttpMethod.Get,
                ConstruirUri(urlServidor, "auth/me"),
                contenido: null,
                token,
                cancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.IsSuccessStatusCode)
        {
            throw await ConstruirExcepcionAsync(respuesta, cancellationToken).ConfigureAwait(false);
        }

        UsuarioDto? usuario = await respuesta.Content
            .ReadFromJsonAsync<UsuarioDto>(OpcionesJson, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
        {
            throw new ApiClienteException(
                HttpStatusCode.BadGateway,
                "respuesta_invalida",
                "El servidor devolvió datos de sesión vacíos.");
        }

        return usuario;
    }

    public async Task CambiarPasswordAsync(
        Uri urlServidor,
        string token,
        CambiarPasswordRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urlServidor);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        ArgumentNullException.ThrowIfNull(solicitud);

        using HttpResponseMessage respuesta = await EnviarAsync(
                HttpMethod.Post,
                ConstruirUri(urlServidor, "auth/change-password"),
                contenido: JsonContent.Create(solicitud, options: OpcionesJson),
                token,
                cancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.IsSuccessStatusCode)
        {
            throw await ConstruirExcepcionAsync(respuesta, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task CerrarSesionAsync(
        Uri urlServidor,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urlServidor);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        using HttpResponseMessage respuesta = await EnviarAsync(
                HttpMethod.Post,
                ConstruirUri(urlServidor, "auth/logout"),
                contenido: null,
                token,
                cancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.IsSuccessStatusCode && respuesta.StatusCode != HttpStatusCode.Unauthorized)
        {
            throw await ConstruirExcepcionAsync(respuesta, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo,
        Uri destino,
        HttpContent? contenido,
        string? token,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage peticion = new(metodo, destino)
        {
            Content = contenido
        };

        if (!string.IsNullOrWhiteSpace(token))
        {
            peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        try
        {
            return await _http.SendAsync(peticion, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiClienteException(
                HttpStatusCode.ServiceUnavailable,
                "servidor_no_disponible",
                "No se pudo conectar con el servidor RERUM. Verifique la dirección y la red local.",
                ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiClienteException(
                HttpStatusCode.RequestTimeout,
                "tiempo_agotado",
                "El servidor tardó demasiado en responder. Intente nuevamente.",
                ex);
        }
    }

    private static async Task<ApiClienteException> ConstruirExcepcionAsync(
        HttpResponseMessage respuesta,
        CancellationToken cancellationToken)
    {
        RespuestaError? error = null;

        try
        {
            error = await respuesta.Content
                .ReadFromJsonAsync<RespuestaError>(OpcionesJson, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // Se usa el mensaje por defecto según el código HTTP.
        }

        string codigo = string.IsNullOrWhiteSpace(error?.Codigo)
            ? respuesta.StatusCode.ToString()
            : error.Codigo;

        string mensaje = string.IsNullOrWhiteSpace(error?.Mensaje)
            ? MensajePorEstado(respuesta.StatusCode)
            : error.Mensaje;

        return new ApiClienteException(respuesta.StatusCode, codigo, mensaje);
    }

    private static string MensajePorEstado(HttpStatusCode estado) => estado switch
    {
        HttpStatusCode.Unauthorized => "Usuario o contraseña incorrectos.",
        HttpStatusCode.Conflict => "Ya existe una sesión activa para esta cuenta en otro equipo.",
        HttpStatusCode.Locked => "La cuenta está bloqueada temporalmente por intentos fallidos.",
        HttpStatusCode.Forbidden => "No tiene permiso para realizar esta acción.",
        HttpStatusCode.BadRequest => "Los datos ingresados no son válidos.",
        _ => $"El servidor devolvió un error inesperado ({(int)estado})."
    };

    private static Uri ConstruirUri(Uri baseUri, string rutaRelativa)
    {
        string baseConBarra = baseUri.ToString().TrimEnd('/') + "/";
        return new Uri(new Uri(baseConBarra, UriKind.Absolute), rutaRelativa);
    }

    private static string SanitizarTokenUserAgent(string valor)
    {
        char[] permitidos = valor
            .Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')
            .Take(40)
            .ToArray();

        return permitidos.Length == 0 ? "Equipo" : new string(permitidos);
    }
}
