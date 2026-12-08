using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Modules.Usuarios.Services;

public interface IClienteUsuariosApi
{
    Task<IReadOnlyList<UsuarioDto>> ListarAsync(
        Uri urlServidor,
        string token,
        string? nombre,
        string? rol,
        bool? activo,
        CancellationToken cancellationToken = default);

    Task<UsuarioDto> CrearAsync(
        Uri urlServidor,
        string token,
        CrearUsuarioRequest solicitud,
        CancellationToken cancellationToken = default);

    Task<UsuarioDto> ActualizarAsync(
        Uri urlServidor,
        string token,
        int idUsuario,
        ActualizarUsuarioRequest solicitud,
        CancellationToken cancellationToken = default);

    Task RestablecerPasswordAsync(
        Uri urlServidor,
        string token,
        int idUsuario,
        RestablecerPasswordUsuarioRequest solicitud,
        CancellationToken cancellationToken = default);

    Task<UsuarioDto> TransferirPresidenciaAsync(Uri urlServidor, string token,
        TransferirPresidenciaRequest solicitud, CancellationToken cancellationToken = default);

    Task<UsuarioDto> CambiarRolAsync(Uri urlServidor, string token, int idUsuario,
        CambiarRolUsuarioRequest solicitud, CancellationToken cancellationToken = default);
}
