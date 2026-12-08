using System.Net;
using System.Net.Http;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Usuarios.Services;

public sealed class ClienteUsuariosApi : IClienteUsuariosApi
{
    private readonly ClienteModuloApi _cliente;

    public ClienteUsuariosApi(ClienteApi cliente) : this(new ClienteModuloApi(cliente))
    {
    }

    internal ClienteUsuariosApi(ClienteModuloApi cliente) => _cliente = cliente;

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(Uri urlServidor, string token, string? nombre,
        string? rol, bool? activo, CancellationToken cancellationToken = default)
    {
        string query = string.Join('&', new[]
        {
            string.IsNullOrWhiteSpace(nombre) ? null : $"nombre={Uri.EscapeDataString(nombre.Trim())}",
            string.IsNullOrWhiteSpace(rol) ? null : $"rol={Uri.EscapeDataString(rol)}",
            activo is null ? null : $"activo={activo.Value.ToString().ToLowerInvariant()}"
        }.Where(valor => valor is not null));
        return await _cliente.EnviarAsync<UsuarioDto[]>(HttpMethod.Get, urlServidor,
            "/usuarios" + (query.Length == 0 ? string.Empty : $"?{query}"), token, null, cancellationToken) ?? [];
    }

    public Task<UsuarioDto> CrearAsync(Uri urlServidor, string token, CrearUsuarioRequest solicitud,
        CancellationToken cancellationToken = default)
        => GuardarAsync(HttpMethod.Post, urlServidor, "/usuarios", token, solicitud, cancellationToken);

    public Task<UsuarioDto> ActualizarAsync(Uri urlServidor, string token, int idUsuario,
        ActualizarUsuarioRequest solicitud, CancellationToken cancellationToken = default)
        => GuardarAsync(HttpMethod.Put, urlServidor, $"/usuarios/{idUsuario}", token, solicitud, cancellationToken);

    public async Task RestablecerPasswordAsync(Uri urlServidor, string token, int idUsuario,
        RestablecerPasswordUsuarioRequest solicitud, CancellationToken cancellationToken = default)
        => await _cliente.EnviarAsync<object>(HttpMethod.Post, urlServidor, $"/usuarios/{idUsuario}/restablecer-password",
            token, solicitud, cancellationToken);

    public async Task<UsuarioDto> TransferirPresidenciaAsync(Uri urlServidor, string token,
        TransferirPresidenciaRequest solicitud, CancellationToken cancellationToken = default)
        => await _cliente.EnviarAsync<UsuarioDto>(HttpMethod.Post, urlServidor, "/usuarios/transferir-presidencia",
            token, solicitud, cancellationToken)
            ?? throw new ApiClienteException(HttpStatusCode.BadGateway, "respuesta_invalida", "El servidor devolvió una respuesta vacía.");

    public async Task<UsuarioDto> CambiarRolAsync(Uri urlServidor, string token, int idUsuario,
        CambiarRolUsuarioRequest solicitud, CancellationToken cancellationToken = default)
        => await _cliente.EnviarAsync<UsuarioDto>(HttpMethod.Post, urlServidor, $"/usuarios/{idUsuario}/cambiar-rol",
            token, solicitud, cancellationToken)
            ?? throw new ApiClienteException(HttpStatusCode.BadGateway, "respuesta_invalida", "Respuesta vacía del servidor.");

    internal async Task RevocarAsync(Uri origen, string token, int id, CancellationToken cancellationToken)
        => await _cliente.EnviarAsync<object>(HttpMethod.Post, origen, $"/auth/usuarios/{id}/revocar", token, null, cancellationToken);

    private async Task<UsuarioDto> GuardarAsync(HttpMethod metodo, Uri origen, string ruta, string token, object datos,
        CancellationToken cancellationToken)
        => await _cliente.EnviarAsync<UsuarioDto>(metodo, origen, ruta, token, datos, cancellationToken)
            ?? throw new ApiClienteException(HttpStatusCode.BadGateway, "respuesta_invalida", "El servidor devolvió una respuesta vacía.");
}
