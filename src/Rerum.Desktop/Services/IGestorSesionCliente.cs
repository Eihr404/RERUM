namespace Rerum.Desktop.Services;

/// <summary>Causa por la que finalizó la sesión en el cliente WPF.</summary>
public enum MotivoCierreSesion
{
    Manual,
    ExpiradaORevocada
}

/// <summary>Resultado de consultar el estado de la sesión contra la API.</summary>
public enum EstadoVerificacionSesion
{
    Valida,
    Invalida,
    ErrorConexion
}

/// <summary>Detalle emitido al finalizar la sesión activa en el cliente WPF.</summary>
public sealed class SesionFinalizadaEventArgs(MotivoCierreSesion motivo, string? mensaje = null)
    : EventArgs
{
    public MotivoCierreSesion Motivo { get; } = motivo;

    public string? Mensaje { get; } = mensaje;
}

/// <summary>Coordina la vigencia, verificación y cierre controlado de la sesión en WPF.</summary>
public interface IGestorSesionCliente
{
    event EventHandler<SesionFinalizadaEventArgs>? SesionFinalizada;

    Task<EstadoVerificacionSesion> VerificarSesionAsync(CancellationToken cancellationToken = default);

    Task CerrarSesionAsync(CancellationToken cancellationToken = default);

    void ManejarNoAutenticado(string? mensaje = null);
}
