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
    private string? _tokenEnCierre;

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
            return EstadoVerificacionSesion.Invalida;
        }

        string token = _almacen.Token;
        try
        {
            UsuarioDto usuario = await _cliente
                .ObtenerSesionActualAsync(_almacen.UrlServidor, token, cancellationToken);

            if (cancellationToken.IsCancellationRequested || !string.Equals(_almacen.Token, token, StringComparison.Ordinal))
            {
                return EstadoVerificacionSesion.Invalida;
            }

            _almacen.ActualizarUsuario(usuario);
            return EstadoVerificacionSesion.Valida;
        }
        catch (ApiClienteException ex) when (ex.EstadoHttp == HttpStatusCode.Unauthorized)
        {
            if (!cancellationToken.IsCancellationRequested && string.Equals(_almacen.Token, token, StringComparison.Ordinal))
            {
                ManejarNoAutenticado(MensajeSesionExpirada);
            }

            return EstadoVerificacionSesion.Invalida;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return EstadoVerificacionSesion.Invalida;
        }
        catch (ApiClienteException)
        {
            return EstadoVerificacionSesion.ErrorConexion;
        }
    }

    public async Task CerrarSesionAsync(CancellationToken cancellationToken = default)
    {
        if (_almacen.UrlServidor is not Uri servidor || _almacen.Token is not string token
            || string.Equals(_tokenEnCierre, token, StringComparison.Ordinal))
        {
            return;
        }

        _tokenEnCierre = token;
        string? aviso = null;
        try
        {
            await _cliente.CerrarSesionAsync(servidor, token, cancellationToken);
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException)
        {
            aviso = "La sesión local se cerró. El servidor no confirmó el cierre de sesión.";
        }
        finally
        {
            if (string.Equals(_tokenEnCierre, token, StringComparison.Ordinal))
            {
                _tokenEnCierre = null;
            }

            if (string.Equals(_almacen.Token, token, StringComparison.Ordinal))
            {
                _almacen.Limpiar();
                SesionFinalizada?.Invoke(this, new SesionFinalizadaEventArgs(MotivoCierreSesion.Manual, aviso));
            }
        }
    }

    public void ManejarNoAutenticado(string? mensaje = null)
    {
        if (!_almacen.EstaAutenticado)
        {
            return;
        }
        _almacen.Limpiar();
        SesionFinalizada?.Invoke(
            this,
            new SesionFinalizadaEventArgs(
                MotivoCierreSesion.ExpiradaORevocada,
                string.IsNullOrWhiteSpace(mensaje) ? MensajeSesionExpirada : mensaje));
    }
}
