namespace Rerum.Application.Autenticacion;

/// <summary>Valida, cierra y revoca sesiones de usuario.</summary>
public interface IServicioSesiones
{
    /// <summary>
    /// Comprueba que el token corresponda a una sesión activa, vigente y de una
    /// cuenta habilitada, y actualiza la última actividad cuando se solicita. Devuelve <c>null</c>
    /// cuando el token no es válido; nunca expone el token.
    /// </summary>
    Task<ResultadoValidacionSesion?> ValidarTokenAsync(
        string? token,
        bool registrarActividad = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cierra la sesión indicada cuando pertenece al usuario y sigue activa.
    /// Devuelve <c>false</c> si ya estaba cerrada, revocada o no corresponde.
    /// </summary>
    Task<bool> CerrarSesionAsync(
        Guid idSesion,
        int idUsuario,
        string? equipo = null,
        string? direccionIp = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revoca todas las sesiones activas del usuario indicado. Devuelve cuántas
    /// sesiones se revocaron y registra la acción a nombre del administrador.
    /// </summary>
    Task<int> RevocarSesionesUsuarioAsync(
        int idUsuario,
        int idAdministrador,
        string? equipo = null,
        string? direccionIp = null,
        CancellationToken cancellationToken = default);
}
