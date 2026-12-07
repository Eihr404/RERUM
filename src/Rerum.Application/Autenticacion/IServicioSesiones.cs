namespace Rerum.Application.Autenticacion;

/// <summary>Valida tokens de sesión presentados en cada petición.</summary>
public interface IServicioSesiones
{
    /// <summary>
    /// Comprueba que el token corresponda a una sesión activa, vigente y de una
    /// cuenta habilitada, y actualiza la última actividad. Devuelve <c>null</c>
    /// cuando el token no es válido; nunca expone el token.
    /// </summary>
    Task<ResultadoValidacionSesion?> ValidarTokenAsync(
        string? token,
        CancellationToken cancellationToken = default);
}
