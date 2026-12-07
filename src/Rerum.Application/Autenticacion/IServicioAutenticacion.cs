namespace Rerum.Application.Autenticacion;

/// <summary>Inicia sesión, cambia contraseñas y aplica la regla de una sola sesión activa.</summary>
public interface IServicioAutenticacion
{
    /// <summary>
    /// Valida las credenciales, la vigencia de la cuenta y el bloqueo temporal,
    /// y crea la sesión con un token opaco. Lanza <see cref="AutenticacionFallidaException"/>
    /// cuando el acceso no procede.
    /// </summary>
    Task<ResultadoLogin> IniciarSesionAsync(
        SolicitudLogin solicitud,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cambia la contraseña de la cuenta autenticada después de verificar la
    /// actual y la política mínima. Lanza <see cref="CambioPasswordFallidaException"/>
    /// cuando el cambio no procede.
    /// </summary>
    Task CambiarPasswordAsync(
        SolicitudCambioPassword solicitud,
        CancellationToken cancellationToken = default);
}
