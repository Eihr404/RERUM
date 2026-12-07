using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;

namespace Rerum.Server.Autenticacion;

/// <summary>Identidad de la sesión validada para la petición en curso.</summary>
public sealed class ContextoUsuario : IContextoUsuario
{
    /// <inheritdoc />
    public Usuario? Usuario { get; private set; }

    /// <inheritdoc />
    public bool EstaAutenticado => Usuario is not null;

    /// <inheritdoc />
    public void Establecer(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        Usuario = usuario;
    }

    /// <inheritdoc />
    public void Limpiar() => Usuario = null;
}
