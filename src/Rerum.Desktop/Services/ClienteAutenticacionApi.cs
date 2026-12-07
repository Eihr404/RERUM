using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Services;

/// <summary>Adaptador de autenticación sobre el transporte común de RERUM.</summary>
public sealed class ClienteAutenticacionApi(ClienteApi cliente, Func<Uri, CancellationToken>? tokenDestino = null)
    : IClienteAutenticacionApi
{
    public async Task<bool> VerificarServidorAsync(Uri urlServidor, CancellationToken cancellationToken = default)
    {
        ConfiguracionServidor destino = Validar(urlServidor);
        using var operacion = Vincular(urlServidor, cancellationToken);
        var respuesta = await cliente.ConsultarSaludAsync(destino, false, operacion.Token).ConfigureAwait(false);
        return respuesta.Estado == EstadoRespuestaApi.Correcta
            && respuesta.Datos is { Status: "ok", Checks: not null };
    }

    public async Task<LoginResponse> IniciarSesionAsync(Uri urlServidor, LoginRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        var respuesta = await EnviarAsync<LoginResponse>(urlServidor, HttpMethod.Post, "/auth/login", solicitud, null,
            cancellationToken).ConfigureAwait(false);
        return respuesta.Datos ?? throw new ApiClienteException(HttpStatusCode.BadGateway, "respuesta_invalida", MensajeInvalido);
    }

    public async Task<UsuarioDto> ObtenerSesionActualAsync(Uri urlServidor, string token,
        CancellationToken cancellationToken = default)
    {
        var respuesta = await EnviarAsync<UsuarioDto>(urlServidor, HttpMethod.Get, "/auth/me", null, token,
            cancellationToken).ConfigureAwait(false);
        return respuesta.Datos ?? throw new ApiClienteException(HttpStatusCode.BadGateway, "respuesta_invalida", MensajeInvalido);
    }

    public async Task CambiarPasswordAsync(Uri urlServidor, string token, CambiarPasswordRequest solicitud,
        CancellationToken cancellationToken = default)
        => await EnviarAsync<object>(urlServidor, HttpMethod.Post, "/auth/change-password", solicitud, token,
            cancellationToken).ConfigureAwait(false);

    public async Task CerrarSesionAsync(Uri urlServidor, string token, CancellationToken cancellationToken = default)
    {
        try
        {
            await EnviarAsync<object>(urlServidor, HttpMethod.Post, "/auth/logout", null, token, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ApiClienteException ex) when (ex.EstadoHttp == HttpStatusCode.Unauthorized)
        {
            // El servidor ya no reconoce la sesión.
        }
    }

    private const string MensajeInvalido = "El servidor devolvió una respuesta inesperada.";

    private async Task<ResultadoApi<T>> EnviarAsync<T>(Uri url, HttpMethod metodo, string ruta, object? datos,
        string? token, CancellationToken cancellationToken)
    {
        ConfiguracionServidor destino = Validar(url);
        using var operacion = Vincular(url, cancellationToken);
        var resultado = await cliente.EnviarAsync<T>(destino, metodo, ruta, datos,
            token is null ? null : new AuthenticationHeaderValue("Bearer", token), operacion.Token).ConfigureAwait(false);
        operacion.Token.ThrowIfCancellationRequested();
        if (resultado.Estado == EstadoRespuestaApi.Correcta)
        {
            return resultado;
        }

        var (codigo, mensaje) = resultado.CodigoHttp switch
        {
            HttpStatusCode.Unauthorized when ruta == "/auth/login" =>
                ("credenciales_invalidas", "Usuario o contraseña incorrectos."),
            HttpStatusCode.Unauthorized => ("no_autenticado", "La sesión no es válida o ha vencido."),
            HttpStatusCode.Conflict when ruta == "/auth/login" =>
                ("sesion_activa", "Ya existe una sesión activa en otro equipo."),
            HttpStatusCode.Locked => ("cuenta_bloqueada", "La cuenta está bloqueada temporalmente."),
            _ => (resultado.Estado.ToString(), resultado.Mensaje)
        };
        throw new ApiClienteException(resultado.CodigoHttp ?? HttpStatusCode.ServiceUnavailable, codigo, mensaje);
    }

    private CancellationTokenSource Vincular(Uri url, CancellationToken cancellationToken)
        => CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, tokenDestino?.Invoke(url) ?? CancellationToken.None);

    private static ConfiguracionServidor Validar(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!ConfiguracionServidor.IntentarDesdeHttps(url.OriginalString, out var configuracion))
        {
            throw new ApiClienteException(HttpStatusCode.BadRequest, "destino_invalido",
                "Para iniciar sesión configura una dirección HTTPS válida.");
        }

        return configuracion;
    }
}
