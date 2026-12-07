using System.Net;
using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Services;

/// <summary>Implementación de <see cref="IGestorSesionCliente"/> sobre el almacén en memoria.</summary>
public sealed class GestorSesionCliente : IGestorSesionCliente
{
    public const string MensajeSesionExpirada =
        "Tu sesión expiró o fue cerrada por un administrador. Inicia sesión nuevamente.";

    private readonly IClienteAutenticacionApi _cliente;
    private readonly IAlmacenSesion _almacen;
    private bool _cierreEnCurso;

    public GestorSesionCliente(
        IClienteAutenticacionApi cliente,
        IAlmacenSesion almacen)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ArgumentNullException.ThrowIfNull(almacen);

        _cliente = cliente;
        _almacen = almacen;
    }

    public event EventHandler<SesionFinalizadaEventArgs>? SesionFinalizada;

    public async Task<EstadoVerificacionSesion> VerificarSesionAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_almacen.EstaAutenticado
            || _almacen.UrlServidor is null
            || string.IsNullOrWhiteSpace(_almacen.Token))
        {
            ManejarNoAutenticado();
            return EstadoVerificacionSesion.Invalida;
        }

        try
        {
            UsuarioDto usuario = await _cliente
                .ObtenerSesionActualAsync(_almacen.UrlServidor, _almacen.Token, cancellationToken)
                .ConfigureAwait(false);

            _almacen.ActualizarUsuario(usuario);
            return EstadoVerificacionSesion.Valida;
        }
        catch (ApiClienteException ex) when (ex.EstadoHttp == HttpStatusCode.Unauthorized)
        {
            ManejarNoAutenticado(MensajeSesionExpirada);
            return EstadoVerificacionSesion.Invalida;
        }
        catch (ApiClienteException)
        {
            return EstadoVerificacionSesion.ErrorConexion;
        }
    }

    public async Task CerrarSesionAsync(CancellationToken cancellationToken = default)
    {
        if (_cierreEnCurso)
        {
            return;
        }

        _cierreEnCurso = true;
        try
        {
            if (_almacen.EstaAutenticado
                && _almacen.UrlServidor is not null
                && !string.IsNullOrWhiteSpace(_almacen.Token))
            {
                try
                {
                    await _cliente
                        .CerrarSesionAsync(_almacen.UrlServidor, _almacen.Token, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (ApiClienteException)
                {
                    // Siempre se limpia la sesión local aunque falle la comunicación con la API.
                }
                catch (OperationCanceledException)
                {
                    // Si se cancela por cierre de ventana, limpiar igual la sesión en memoria.
                }
            }
        }
        finally
        {
            _almacen.Limpiar();
            _cierreEnCurso = false;
            SesionFinalizada?.Invoke(this, new SesionFinalizadaEventArgs(MotivoCierreSesion.Manual));
        }
    }

    public void ManejarNoAutenticado(string? mensaje = null)
    {
        _almacen.Limpiar();
        SesionFinalizada?.Invoke(
            this,
            new SesionFinalizadaEventArgs(
                MotivoCierreSesion.ExpiradaORevocada,
                string.IsNullOrWhiteSpace(mensaje) ? MensajeSesionExpirada : mensaje));
    }
}
