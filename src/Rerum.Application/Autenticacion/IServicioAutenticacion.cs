namespace Rerum.Application.Autenticacion;

/// <summary>Inicia sesión y aplica la regla de una sola sesión activa.</summary>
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
}
