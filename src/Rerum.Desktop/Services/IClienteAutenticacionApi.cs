using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Services;

/// <summary>Cliente HTTP para los endpoints de autenticación y verificación de servidor.</summary>
public interface IClienteAutenticacionApi
{
    Task<bool> VerificarServidorAsync(
        Uri urlServidor,
        CancellationToken cancellationToken = default);

    Task<LoginResponse> IniciarSesionAsync(
        Uri urlServidor,
        LoginRequest solicitud,
        CancellationToken cancellationToken = default);

    Task<UsuarioDto> ObtenerSesionActualAsync(
        Uri urlServidor,
        string token,
        CancellationToken cancellationToken = default);

    Task CambiarPasswordAsync(
        Uri urlServidor,
        string token,
        CambiarPasswordRequest solicitud,
        CancellationToken cancellationToken = default);

    Task CerrarSesionAsync(
        Uri urlServidor,
        string token,
        CancellationToken cancellationToken = default);
}
