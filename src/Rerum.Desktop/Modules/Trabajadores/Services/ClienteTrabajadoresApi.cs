using System.Net;
using System.Net.Http;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Trabajadores.Services;

public sealed class ClienteTrabajadoresApi : IClienteTrabajadoresApi
{
    private readonly ClienteModuloApi _cliente;

    public ClienteTrabajadoresApi(ClienteApi cliente) : this(new ClienteModuloApi(cliente))
    {
    }

    internal ClienteTrabajadoresApi(ClienteModuloApi cliente) => _cliente = cliente;

    public async Task<IReadOnlyList<TrabajadorDto>> ListarAsync(Uri urlServidor, string token, string? buscar,
        int? idAreaTrabajo, bool? activo, CancellationToken cancellationToken = default)
    {
        string query = string.Join('&', new[]
        {
            string.IsNullOrWhiteSpace(buscar) ? null : $"buscar={Uri.EscapeDataString(buscar.Trim())}",
            idAreaTrabajo is null ? null : $"idArea={idAreaTrabajo.Value}",
            activo is null ? null : $"activo={activo.Value.ToString().ToLowerInvariant()}"
        }.Where(valor => valor is not null));
        return await _cliente.EnviarAsync<TrabajadorDto[]>(HttpMethod.Get, urlServidor,
            "/trabajadores" + (query.Length == 0 ? string.Empty : $"?{query}"), token, null, cancellationToken) ?? [];
    }

    public async Task<IReadOnlyList<AreaTrabajoDto>> ListarAreasAsync(Uri urlServidor, string token,
        CancellationToken cancellationToken = default)
        => await _cliente.EnviarAsync<AreaTrabajoDto[]>(HttpMethod.Get, urlServidor, "/trabajadores/areas", token, null,
            cancellationToken) ?? [];

    public Task<TrabajadorDto> CrearAsync(Uri urlServidor, string token, GuardarTrabajadorRequest solicitud,
        CancellationToken cancellationToken = default)
        => GuardarAsync(HttpMethod.Post, urlServidor, "/trabajadores", token, solicitud, cancellationToken);

    public Task<TrabajadorDto> ActualizarAsync(Uri urlServidor, string token, int idTrabajador,
        GuardarTrabajadorRequest solicitud, CancellationToken cancellationToken = default)
        => GuardarAsync(HttpMethod.Put, urlServidor, $"/trabajadores/{idTrabajador}", token, solicitud, cancellationToken);

    private async Task<TrabajadorDto> GuardarAsync(HttpMethod metodo, Uri origen, string ruta, string token, object datos,
        CancellationToken cancellationToken)
        => await _cliente.EnviarAsync<TrabajadorDto>(metodo, origen, ruta, token, datos, cancellationToken)
            ?? throw new ApiClienteException(HttpStatusCode.BadGateway, "respuesta_invalida", "El servidor devolvió una respuesta vacía.");
}
