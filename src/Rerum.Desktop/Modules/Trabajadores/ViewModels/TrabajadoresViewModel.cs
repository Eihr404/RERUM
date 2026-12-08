using System.Collections.ObjectModel;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Modules.Trabajadores.Services;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Trabajadores.ViewModels;

public sealed class TrabajadoresViewModel(IClienteTrabajadoresApi cliente, IAlmacenSesion sesion)
{
    public bool PuedeEscribir => sesion.UsuarioActual is { Activo: true, Rol: "r_admin", SoloLectura: false };

    public ObservableCollection<TrabajadorDto> Trabajadores { get; } = [];

    public ObservableCollection<AreaTrabajoDto> Areas { get; } = [];

    public string? Buscar { get; set; }

    public int? IdAreaFiltro { get; set; }

    public bool? ActivoFiltro { get; set; }

    public string? MensajeError { get; private set; }

    public bool EstaOcupado { get; private set; }

    public async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        Uri url = ObtenerUrl();
        string token = ObtenerToken();
        EstaOcupado = true;
        MensajeError = null;
        try
        {
            IReadOnlyList<AreaTrabajoDto> areas = await cliente.ListarAreasAsync(url, token, cancellationToken)
                .ConfigureAwait(true);
            IReadOnlyList<TrabajadorDto> trabajadores = await cliente.ListarAsync(
                    url, token, Buscar, IdAreaFiltro, ActivoFiltro, cancellationToken)
                .ConfigureAwait(true);

            Areas.Clear();
            foreach (AreaTrabajoDto area in areas)
            {
                Areas.Add(area);
            }

            Trabajadores.Clear();
            foreach (TrabajadorDto trabajador in trabajadores)
            {
                Trabajadores.Add(trabajador);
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

    public async Task CrearAsync(GuardarTrabajadorRequest solicitud, CancellationToken cancellationToken = default)
    {
        await GuardarAsync(
            () => cliente.CrearAsync(ObtenerUrl(), ObtenerToken(), solicitud, cancellationToken),
            cancellationToken).ConfigureAwait(true);
    }

    public async Task ActualizarAsync(
        int idTrabajador,
        GuardarTrabajadorRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        await GuardarAsync(
            () => cliente.ActualizarAsync(ObtenerUrl(), ObtenerToken(), idTrabajador, solicitud, cancellationToken),
            cancellationToken).ConfigureAwait(true);
    }

    private async Task GuardarAsync(Func<Task<TrabajadorDto>> guardar, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        EstaOcupado = true;
        MensajeError = null;
        try
        {
            await guardar().ConfigureAwait(true);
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

    private Uri ObtenerUrl()
        => sesion.UrlServidor ?? throw new InvalidOperationException("La sesión no tiene servidor configurado.");

    private string ObtenerToken()
        => sesion.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");
}
