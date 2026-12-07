using System.Collections.ObjectModel;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Usuarios.Services;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Usuarios.ViewModels;

public sealed class UsuariosViewModel
{
    private readonly IClienteUsuariosApi _cliente;
    private readonly IAlmacenSesion _sesion;

    public UsuariosViewModel(IClienteUsuariosApi cliente, IAlmacenSesion sesion)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ArgumentNullException.ThrowIfNull(sesion);
        _cliente = cliente;
        _sesion = sesion;
    }

    public ObservableCollection<UsuarioDto> Usuarios { get; } = [];

    public string? NombreFiltro { get; set; }

    public string? RolFiltro { get; set; }

    public bool? ActivoFiltro { get; set; }

    public string? MensajeError { get; private set; }

    public bool EstaOcupado { get; private set; }

    public async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        Uri url = _sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");
        string token = _sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
        EstaOcupado = true;
        MensajeError = null;
        try
        {
            IReadOnlyList<UsuarioDto> resultado = await _cliente.ListarAsync(
                url, token, NombreFiltro, RolFiltro, ActivoFiltro, cancellationToken).ConfigureAwait(true);
            Usuarios.Clear();
            foreach (UsuarioDto usuario in resultado)
            {
                Usuarios.Add(usuario);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ApiClienteException ex)
        {
            MensajeError = ex.Message;
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    public async Task CrearAsync(CrearUsuarioRequest solicitud, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        Uri url = _sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");
        string token = _sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
        EstaOcupado = true;
        MensajeError = null;
        try
        {
            await _cliente.CrearAsync(url, token, solicitud, cancellationToken).ConfigureAwait(true);
            await CargarAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ApiClienteException ex)
        {
            MensajeError = ex.Message;
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    public async Task ActualizarAsync(
        UsuarioDto usuario,
        ActualizarUsuarioRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        Uri url = _sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");
        string token = _sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
        EstaOcupado = true;
        MensajeError = null;
        try
        {
            await _cliente.ActualizarAsync(url, token, usuario.Id, solicitud, cancellationToken)
                .ConfigureAwait(true);
            await CargarAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ApiClienteException ex)
        {
            MensajeError = ex.Message;
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    public async Task RestablecerPasswordAsync(
        UsuarioDto usuario,
        string passwordTemporal,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        Uri url = _sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");
        string token = _sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
        EstaOcupado = true;
        MensajeError = null;
        try
        {
            await _cliente.RestablecerPasswordAsync(
                url, token, usuario.Id, new RestablecerPasswordUsuarioRequest { PasswordTemporal = passwordTemporal }, cancellationToken)
                .ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ApiClienteException ex)
        {
            MensajeError = ex.Message;
        }
        finally
        {
            EstaOcupado = false;
        }
    }
}
