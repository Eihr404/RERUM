using Rerum.Contracts.Usuarios;

namespace Rerum.Desktop.Services;

/// <summary>Implementación en memoria de <see cref="IAlmacenSesion"/>.</summary>
public sealed class AlmacenSesionEnMemoria : IAlmacenSesion
{
    public string? Token { get; private set; }

    public UsuarioDto? UsuarioActual { get; private set; }

    public Uri? UrlServidor { get; private set; }

    public bool EstaAutenticado => !string.IsNullOrWhiteSpace(Token) && UsuarioActual is not null;

    public void Establecer(string token, UsuarioDto usuario, Uri urlServidor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(urlServidor);

        Token = token;
        UsuarioActual = usuario;
        UrlServidor = urlServidor;
    }

    public void ActualizarUsuario(UsuarioDto usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        UsuarioActual = usuario;
    }

    public void Limpiar()
    {
        Token = null;
        UsuarioActual = null;
        UrlServidor = null;
    }
}
