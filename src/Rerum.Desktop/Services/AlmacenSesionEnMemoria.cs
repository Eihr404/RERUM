using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Services.Conexion;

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

        if (!ConfiguracionServidor.IntentarDesdeHttps(urlServidor.OriginalString, out var configuracion))
        {
            throw new ArgumentException("La sesión requiere un origen HTTPS.", nameof(urlServidor));
        }

        Token = token;
        UsuarioActual = usuario;
        UrlServidor = configuracion.DireccionBase;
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
