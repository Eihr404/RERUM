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

    public bool EsPresidenteActual => _sesion.UsuarioActual is { Activo: true, EsPresidente: true };

    public int? IdUsuarioActual => _sesion.UsuarioActual?.Id;

    public bool PuedeCrearAdministradores => EsPresidenteActual;

    public bool HayPresidenteActivo { get; private set; }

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
            IReadOnlyList<UsuarioDto> presidencia = await _cliente.ListarAsync(
                url, token, null, "r_admin", true, cancellationToken).ConfigureAwait(true);
            HayPresidenteActivo = presidencia.Any(usuario => usuario.Activo && usuario.EsPresidente);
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

    public async Task<bool> CrearAsync(CrearUsuarioRequest solicitud, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        Uri url = _sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");
        string token = _sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
        EstaOcupado = true;
        MensajeError = null;
        bool creada = false;
        try
        {
            await _cliente.CrearAsync(url, token, solicitud, cancellationToken).ConfigureAwait(true);
            creada = true;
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

        return creada;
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

    public async Task<bool> CambiarRolAsync(UsuarioDto usuario, CambiarRolUsuarioRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        if (!EsPresidenteActual || cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        Uri url = _sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");
        string token = _sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
        EstaOcupado = true;
        MensajeError = null;
        bool cambiado = false;
        try
        {
            await _cliente.CambiarRolAsync(url, token, usuario.Id, solicitud, cancellationToken).ConfigureAwait(true);
            cambiado = true;
            await CargarAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException) { }
        catch (ApiClienteException ex) { MensajeError = ex.Message; }
        finally { EstaOcupado = false; }
        return cambiado;
    }

    public async Task<bool> TransferirPresidenciaAsync(int idDestinatario, string passwordActual,
        CancellationToken cancellationToken = default)
    {
        if (!EsPresidenteActual || cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        Uri url = _sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");
        string token = _sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
        EstaOcupado = true;
        MensajeError = null;
        try
        {
            await _cliente.TransferirPresidenciaAsync(url, token,
                new TransferirPresidenciaRequest { IdDestinatario = idDestinatario, PasswordActual = passwordActual }, cancellationToken)
                .ConfigureAwait(true);
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (ApiClienteException ex) { MensajeError = ex.Message; return false; }
        finally { EstaOcupado = false; }
    }
}
