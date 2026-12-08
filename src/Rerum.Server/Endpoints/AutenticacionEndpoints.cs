using System.Globalization;
using System.Security.Claims;
using Rerum.Application.Abstractions;
using Rerum.Application.Autenticacion;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Usuarios;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Server.Autenticacion;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

/// <summary>Endpoints de inicio y cierre de sesión.</summary>
public static class AutenticacionEndpoints
{
    private const string MensajeCredenciales = "Usuario o contraseña incorrectos.";
    private const string MensajeNoAutenticado = "La sesión no es válida o ha vencido.";

    public static IEndpointRouteBuilder MapAutenticacionEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        rutas.MapPost("/auth/login", IniciarSesionAsync).RequireRateLimiting("login");
        rutas.MapPost("/auth/logout", CerrarSesionAsync).RequireAuthorization();
        rutas.MapPost("/auth/change-password", CambiarPasswordAsync).RequireAuthorization();
        rutas.MapGet("/auth/me", ObtenerSesion).WithMetadata(new ConsultaSesionSinActividad()).RequireAuthorization();
        rutas.MapPost("/auth/usuarios/{idUsuario:int}/revocar", RevocarSesionesAsync)
            .RequireAuthorization(politica => politica.RequireRole(RolUsuario.Admin.ACodigo()));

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
                Equipo = OrigenAuditoria.AcotarEquipo(contexto.Request.Headers.UserAgent.ToString()),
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

    private static async Task<IResult> CerrarSesionAsync(
        HttpContext contexto,
        IServicioSesiones sesiones,
        CancellationToken cancellationToken)
    {
        if (!TryObtenerIdentidad(contexto.User, out int idUsuario, out Guid idSesion))
        {
            return Error(StatusCodes.Status401Unauthorized, "no_autenticado", MensajeNoAutenticado);
        }

        await sesiones.CerrarSesionAsync(
                idSesion,
                idUsuario,
                OrigenAuditoria.AcotarEquipo(contexto.Request.Headers.UserAgent.ToString()),
                contexto.Connection.RemoteIpAddress?.ToString(),
                cancellationToken)
            .ConfigureAwait(false);

        return Results.NoContent();
    }

    private static async Task<IResult> CambiarPasswordAsync(
        CambiarPasswordRequest peticion,
        HttpContext contexto,
        IServicioAutenticacion servicio,
        CancellationToken cancellationToken)
    {
        if (peticion is null
            || string.IsNullOrEmpty(peticion.PasswordActual)
            || string.IsNullOrEmpty(peticion.PasswordNueva))
        {
            return Error(
                StatusCodes.Status400BadRequest,
                "datos_invalidos",
                "Debe indicar la contraseña actual y la nueva.");
        }

        if (!int.TryParse(
                contexto.User.FindFirstValue(ClaimTypes.NameIdentifier),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int idUsuario))
        {
            return Error(StatusCodes.Status401Unauthorized, "no_autenticado", MensajeNoAutenticado);
        }

        try
        {
            await servicio.CambiarPasswordAsync(
                    new SolicitudCambioPassword
                    {
                        IdUsuario = idUsuario,
                        PasswordActual = peticion.PasswordActual,
                        PasswordNueva = peticion.PasswordNueva,
                        Equipo = OrigenAuditoria.AcotarEquipo(contexto.Request.Headers.UserAgent.ToString()),
                        DireccionIp = contexto.Connection.RemoteIpAddress?.ToString()
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            return Results.NoContent();
        }
        catch (CambioPasswordFallidaException ex)
        {
            return ex.Motivo switch
            {
                MotivoFalloCambioPassword.CuentaNoDisponible => Error(
                    StatusCodes.Status401Unauthorized,
                    "no_autenticado",
                    MensajeNoAutenticado),

                MotivoFalloCambioPassword.PasswordActualIncorrecta => Error(
                    StatusCodes.Status400BadRequest,
                    "password_actual_incorrecta",
                    ex.Message),

                MotivoFalloCambioPassword.PasswordNoCumplePolitica => Error(
                    StatusCodes.Status400BadRequest,
                    "password_no_cumple_politica",
                    ex.Message),

                _ => Error(
                    StatusCodes.Status400BadRequest,
                    "password_reutilizada",
                    ex.Message)
            };
        }
    }

    private static async Task<IResult> RevocarSesionesAsync(
        int idUsuario,
        HttpContext contexto,
        IServicioSesiones sesiones,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(
                contexto.User.FindFirstValue(ClaimTypes.NameIdentifier),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int idAdministrador))
        {
            return Error(StatusCodes.Status401Unauthorized, "no_autenticado", MensajeNoAutenticado);
        }

        int revocadas;
        try
        {
            revocadas = await sesiones.RevocarSesionesUsuarioAsync(
                idUsuario,
                idAdministrador,
                OrigenAuditoria.AcotarEquipo(contexto.Request.Headers.UserAgent.ToString()),
                contexto.Connection.RemoteIpAddress?.ToString(),
                cancellationToken)
            .ConfigureAwait(false);
        }
        catch (Rerum.Application.Operaciones.AccesoOperacionDenegadoException)
        {
            return Error(StatusCodes.Status403Forbidden, "acceso_denegado", "Los permisos de la cuenta cambiaron.");
        }

        return Results.Ok(new
        {
            usuarioId = idUsuario,
            sesionesRevocadas = revocadas
        });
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

    private static bool TryObtenerIdentidad(
        ClaimsPrincipal usuario,
        out int idUsuario,
        out Guid idSesion)
    {
        idUsuario = 0;
        idSesion = Guid.Empty;

        return int.TryParse(
                usuario.FindFirstValue(ClaimTypes.NameIdentifier),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out idUsuario)
            && Guid.TryParse(usuario.FindFirstValue("sesion"), out idSesion);
    }

    private static IResult Error(int codigo, string codigoError, string mensaje)
        => ErrorApi.Resultado(codigo, codigoError, mensaje);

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
