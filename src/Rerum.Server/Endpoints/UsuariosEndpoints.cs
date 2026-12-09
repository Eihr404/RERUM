using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Usuarios;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Usuarios;
using Rerum.Domain.Comun;
using Rerum.Domain.Enums;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

/// <summary>Endpoints administrativos de cuentas de usuario.</summary>
public static class UsuariosEndpoints
{
    public static IEndpointRouteBuilder MapUsuariosEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/usuarios")
            .RequireAuthorization(PoliticasRerum.PuedeGestionarUsuarios);

        grupo.MapGet("/{id:int}", async (
            int id,
            IUsuariosAdministracionService usuarios,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(Mapear(await usuarios.ObtenerAsync(id, cancellationToken).ConfigureAwait(false)));
            }
            catch (UsuarioAdministracionNoEncontradoException)
            {
                return Error(StatusCodes.Status404NotFound, "usuario_no_encontrado", "No se encontró el usuario.");
            }
        }).WithName("ObtenerUsuario");

        grupo.MapGet("", async (
            string? nombre,
            string? rol,
            bool? activo,
            IUsuariosAdministracionService usuarios,
            CancellationToken cancellationToken) =>
        {
            try
            {
                IReadOnlyList<UsuarioAdministrado> resultado = await usuarios.ListarAsync(
                    new FiltroUsuarios(nombre, rol, activo), cancellationToken).ConfigureAwait(false);
                return Results.Ok(resultado.Select(Mapear).ToArray());
            }
            catch (ArgumentException)
            {
                return Error(StatusCodes.Status400BadRequest, "filtro_invalido", "Revisa los filtros de usuarios.");
            }
        });

        grupo.MapPost("", async (
            CrearUsuarioRequest solicitud,
            IUsuariosAdministracionService usuarios,
            CancellationToken cancellationToken) =>
        {
            try
            {
                UsuarioAdministrado creado = await usuarios.CrearAsync(new CrearUsuario(
                    solicitud.Cedula,
                    solicitud.Nombres,
                    solicitud.Telefono,
                    solicitud.Cargo,
                    solicitud.Rol,
                    solicitud.Usuario,
                    solicitud.PasswordTemporal,
                    solicitud.EsPresidente), cancellationToken).ConfigureAwait(false);
                return Results.CreatedAtRoute("ObtenerUsuario", new { id = creado.Id }, Mapear(creado));
            }
            catch (UsuarioAdministracionDuplicadoException)
            {
                return Error(StatusCodes.Status409Conflict, "usuario_duplicado", "Ya existe un usuario con esos datos.");
            }
            catch (Rerum.Application.Operaciones.AccesoOperacionDenegadoException)
            {
                return Error(StatusCodes.Status403Forbidden, "acceso_denegado", "Los permisos de la cuenta cambiaron.");
            }
            catch (ReglaAdministracionUsuariosException error)
            {
                return Error(StatusCodes.Status409Conflict, "regla_usuario", error.Message);
            }
            catch (ReglaNegocioException)
            {
                return Error(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa los datos ingresados.");
            }
            catch (ArgumentException)
            {
                return Error(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa los datos ingresados.");
            }
            catch (DbUpdateException conflicto) when (conflicto.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
            {
                return Error(StatusCodes.Status409Conflict, "usuario_duplicado", "La cédula, username o presidente ya está asignado.");
            }
        });

        grupo.MapPut("/{id:int}", async (
            int id,
            ActualizarUsuarioRequest solicitud,
            IUsuariosAdministracionService usuarios,
            CancellationToken cancellationToken) =>
        {
            try
            {
                UsuarioAdministrado actualizado = await usuarios.ActualizarAsync(id, new ActualizarUsuario(
                    solicitud.Nombres,
                    solicitud.Telefono,
                    solicitud.Cargo,
                    solicitud.Activo,
                    solicitud.SoloLectura,
                    solicitud.EsPresidente), cancellationToken).ConfigureAwait(false);
                return Results.Ok(Mapear(actualizado));
            }
            catch (UsuarioAdministracionNoEncontradoException)
            {
                return Error(StatusCodes.Status404NotFound, "usuario_no_encontrado", "No se encontró el usuario.");
            }
            catch (Rerum.Application.Operaciones.AccesoOperacionDenegadoException)
            {
                return Error(StatusCodes.Status403Forbidden, "acceso_denegado", "Los permisos de la cuenta cambiaron.");
            }
            catch (ReglaAdministracionUsuariosException error)
            {
                return Error(StatusCodes.Status409Conflict, "regla_usuario", error.Message);
            }
            catch (ReglaNegocioException)
            {
                return Error(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa los datos ingresados.");
            }
            catch (ArgumentException)
            {
                return Error(StatusCodes.Status400BadRequest, "datos_invalidos", "Revisa los datos ingresados.");
            }
            catch (DbUpdateException conflicto) when (conflicto.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
            {
                return Error(StatusCodes.Status409Conflict, "presidente_duplicado", "Ya existe una cuenta marcada como presidente.");
            }
        });

        grupo.MapPost("/{id:int}/restablecer-password", async (
            int id,
            RestablecerPasswordUsuarioRequest solicitud,
            IUsuariosAdministracionService usuarios,
            CancellationToken cancellationToken) =>
        {
            try
            {
                await usuarios.RestablecerPasswordAsync(id, solicitud.PasswordTemporal, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            }
            catch (UsuarioAdministracionNoEncontradoException)
            {
                return Error(StatusCodes.Status404NotFound, "usuario_no_encontrado", "No se encontró el usuario.");
            }
            catch (Rerum.Application.Operaciones.AccesoOperacionDenegadoException)
            {
                return Error(StatusCodes.Status403Forbidden, "acceso_denegado", "Los permisos de la cuenta cambiaron.");
            }
            catch (ReglaNegocioException)
            {
                return Error(StatusCodes.Status400BadRequest, "password_invalido", "La contraseña no cumple los requisitos.");
            }
            catch (ArgumentException)
            {
                return Error(StatusCodes.Status400BadRequest, "password_invalido", "La contraseña no cumple los requisitos.");
            }
        });

        grupo.MapPost("/{id:int}/cambiar-rol", async (
            int id,
            CambiarRolUsuarioRequest solicitud,
            IUsuariosAdministracionService usuarios,
            CancellationToken cancellationToken) =>
        {
            try
            {
                UsuarioAdministrado actualizado = await usuarios.CambiarRolAsync(id,
                    new CambioRolUsuario(solicitud.Rol, solicitud.SoloLectura, solicitud.PasswordActual),
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(Mapear(actualizado));
            }
            catch (UsuarioAdministracionNoEncontradoException)
            {
                return Error(StatusCodes.Status404NotFound, "usuario_no_encontrado", "No se encontró el usuario.");
            }
            catch (ConfirmacionPresidencialFallidaException error)
            {
                return Error(StatusCodes.Status409Conflict, "confirmacion_fallida", error.Message);
            }
            catch (Rerum.Application.Operaciones.AccesoOperacionDenegadoException error)
            {
                return Error(StatusCodes.Status403Forbidden, "acceso_denegado", error.Message);
            }
            catch (ReglaAdministracionUsuariosException error)
            {
                return Error(StatusCodes.Status409Conflict, "cambio_rol_rechazado", error.Message);
            }
            catch (ArgumentException)
            {
                return Error(StatusCodes.Status400BadRequest, "rol_invalido", "Seleccione un rol válido.");
            }
        }).WithName("CambiarRolUsuario");

        grupo.MapPost("/transferir-presidencia", async (
            TransferirPresidenciaRequest solicitud,
            IUsuariosAdministracionService usuarios,
            CancellationToken cancellationToken) =>
        {
            try
            {
                UsuarioAdministrado transferido = await usuarios.TransferirPresidenciaAsync(
                    new TransferenciaPresidencia(solicitud.IdDestinatario, solicitud.PasswordActual), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(Mapear(transferido));
            }
            catch (ConfirmacionPresidencialFallidaException error)
            {
                return Error(StatusCodes.Status409Conflict, "confirmacion_fallida", error.Message);
            }
            catch (ReglaAdministracionUsuariosException error)
            {
                return Error(StatusCodes.Status409Conflict, "transferencia_presidencial_rechazada", error.Message);
            }
            catch (ArgumentOutOfRangeException)
            {
                return Error(StatusCodes.Status400BadRequest, "destinatario_invalido", "Seleccione un administrador destinatario válido.");
            }
        }).WithName("TransferirPresidencia");

        return rutas;
    }

    private static UsuarioDto Mapear(UsuarioAdministrado usuario) => new()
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

    private static IResult Error(int estado, string codigo, string mensaje)
        => ErroresOperaciones.Error(estado, codigo, mensaje);
}
