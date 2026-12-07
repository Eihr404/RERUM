using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Services;

/// <summary>
/// Almacén en memoria para el token y el usuario de la sesión activa.
/// Nunca persiste el token en disco ni en archivos de configuración.
/// </summary>
public interface IAlmacenSesion
{
    string? Token { get; }

    UsuarioDto? UsuarioActual { get; }

    Uri? UrlServidor { get; }

    bool EstaAutenticado { get; }

    void Establecer(string token, UsuarioDto usuario, Uri urlServidor);

    void ActualizarUsuario(UsuarioDto usuario);

    void Limpiar();
}
