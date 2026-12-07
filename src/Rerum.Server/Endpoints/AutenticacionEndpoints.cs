using Rerum.Application.Abstractions;
using Rerum.Application.Autenticacion;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Usuarios;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;

namespace Rerum.Server.Endpoints;

/// <summary>Endpoints de inicio de sesión.</summary>
public static class AutenticacionEndpoints
{
    private const string MensajeCredenciales = "Usuario o contraseña incorrectos.";
    private const string MensajeNoAutenticado = "La sesión no es válida o ha vencido.";

    public static IEndpointRouteBuilder MapAutenticacionEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        rutas.MapPost("/auth/login", IniciarSesionAsync);
        rutas.MapGet("/auth/me", ObtenerSesion).RequireAuthorization();

        return rutas;
    }

    private static async Task<IResult> IniciarSesionAsync(
        LoginRequest peticion,
        IServicioAutenticacion servicio,
        HttpContext contexto,
        CancellationToken cancellationToken)
    {
        if (peticion is null
            || string.IsNullOrWhiteSpace(peticion.Usuario)
            || string.IsNullOrEmpty(peticion.Password))
        {
            return Error(StatusCodes.Status401Unauthorized, "credenciales_invalidas", MensajeCredenciales);
        }

        try
        {
            SolicitudLogin solicitud = new()
            {
                Usuario = peticion.Usuario,
                Password = peticion.Password,
                Equipo = contexto.Request.Headers.UserAgent.ToString(),
                DireccionIp = contexto.Connection.RemoteIpAddress?.ToString()
            };

            ResultadoLogin resultado = await servicio
                .IniciarSesionAsync(solicitud, cancellationToken)
                .ConfigureAwait(false);

            return Results.Ok(new LoginResponse
            {
                Token = resultado.Token,
                Usuario = MapearUsuario(resultado.Usuario),
                DebeCambiarPassword = resultado.Usuario.DebeCambiarPassword
            });
        }
        catch (AutenticacionFallidaException ex)
        {
            return ex.Motivo switch
            {
                MotivoFalloAutenticacion.SesionActiva => Error(
                    StatusCodes.Status409Conflict,
                    "sesion_activa",
                    ex.Message),

                MotivoFalloAutenticacion.CuentaBloqueada => Error(
                    StatusCodes.Status423Locked,
                    "cuenta_bloqueada",
                    ex.Message),

                _ => Error(
                    StatusCodes.Status401Unauthorized,
                    "credenciales_invalidas",
                    MensajeCredenciales)
            };
        }
    }

    private static IResult ObtenerSesion(IContextoUsuario contexto)
    {
        Usuario? usuario = contexto.Usuario;

        if (usuario is null)
        {
            return Error(StatusCodes.Status401Unauthorized, "no_autenticado", MensajeNoAutenticado);
        }

        return Results.Ok(MapearUsuario(usuario));
    }

    private static IResult Error(int codigo, string codigoError, string mensaje)
        => Results.Json(
            new RespuestaError
            {
                Codigo = codigoError,
                Mensaje = mensaje
            },
            statusCode: codigo);

    private static UsuarioDto MapearUsuario(Usuario usuario) => new()
    {
        Id = usuario.Id,
        Cedula = usuario.Cedula,
        Nombres = usuario.Nombres,
        Telefono = usuario.Telefono,
        Cargo = usuario.Cargo,
        Rol = usuario.Rol.ACodigo(),
        Usuario = usuario.Username,
        Activo = usuario.Activo,
        DebeCambiarPassword = usuario.DebeCambiarPassword,
        EsPresidente = usuario.EsPresidente,
        SoloLectura = usuario.SoloLectura,
        UltimoAcceso = usuario.UltimoAcceso
    };
}
