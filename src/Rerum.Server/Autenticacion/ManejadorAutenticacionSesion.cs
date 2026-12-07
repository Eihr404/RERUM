using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Rerum.Application.Abstractions;
using Rerum.Application.Autenticacion;
using Rerum.Contracts.Comun;
using Rerum.Domain.Comun;
using Rerum.Infrastructure.Persistence;

namespace Rerum.Server.Autenticacion;

/// <summary>
/// Esquema de autenticación basado en el token opaco de SESION_USUARIO. Lee la
/// cabecera <c>Authorization: Bearer &lt;token&gt;</c>, valida la sesión con
/// <see cref="IServicioSesiones"/> y expone la identidad al resto de la API.
/// </summary>
public sealed class ManejadorAutenticacionSesion : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Esquema = "Sesion";

    private const string PrefijoBearer = "Bearer ";

    private readonly IContextoUsuario _contextoUsuario;

    public ManejadorAutenticacionSesion(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IContextoUsuario contextoUsuario)
        : base(options, logger, encoder)
    {
        ArgumentNullException.ThrowIfNull(contextoUsuario);

        _contextoUsuario = contextoUsuario;
    }

    /// <inheritdoc />
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? token = ObtenerToken();

        if (token is null)
        {
            return AuthenticateResult.NoResult();
        }

        if (Context.RequestServices.GetService(typeof(IUnidadDeTrabajo)) is null)
        {
            return AuthenticateResult.NoResult();
        }

        IServicioSesiones? sesiones = Context.RequestServices
            .GetService(typeof(IServicioSesiones)) as IServicioSesiones;

        if (sesiones is null)
        {
            return AuthenticateResult.NoResult();
        }

        ResultadoValidacionSesion? resultado = await sesiones
            .ValidarTokenAsync(token,
                registrarActividad: Context.GetEndpoint()?.Metadata.GetMetadata<ConsultaSesionSinActividad>() is null,
                cancellationToken: Context.RequestAborted)
            .ConfigureAwait(false);

        if (resultado is null)
        {
            return AuthenticateResult.Fail("Token de sesión inválido o vencido.");
        }

        _contextoUsuario.Establecer(resultado.Usuario);
        CompletarAuditoria(resultado);

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, resultado.Usuario.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, resultado.Usuario.Username),
            new(ClaimTypes.Role, resultado.Usuario.Rol.ACodigo()),
            new("sesion", resultado.Sesion.Id.ToString())
        ];

        ClaimsIdentity identidad = new(claims, Scheme.Name);
        AuthenticationTicket ticket = new(new ClaimsPrincipal(identidad), Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }

    /// <inheritdoc />
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";

        await Response.WriteAsJsonAsync(new RespuestaError
        {
            Codigo = "no_autenticado",
            Mensaje = "La sesión no es válida o ha vencido."
        }).ConfigureAwait(false);
    }

    private string? ObtenerToken()
    {
        string encabezado = Request.Headers.Authorization.ToString();

        if (string.IsNullOrWhiteSpace(encabezado)
            || !encabezado.StartsWith(PrefijoBearer, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string token = encabezado[PrefijoBearer.Length..].Trim();
        return token.Length == 0 ? null : token;
    }

    private void CompletarAuditoria(ResultadoValidacionSesion resultado)
    {
        if (Context.RequestServices.GetService(typeof(ContextoAuditoria)) is ContextoAuditoria auditoria)
        {
            auditoria.IdUsuario = resultado.Usuario.Id;
            auditoria.DireccionIp = Context.Connection.RemoteIpAddress?.ToString();
            auditoria.Equipo = OrigenAuditoria.AcotarEquipo(Request.Headers.UserAgent.ToString());
        }
    }
}
