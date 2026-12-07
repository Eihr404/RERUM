using Rerum.Domain.Entidades;

namespace Rerum.Application.Abstractions;

/// <summary>
/// Identidad de la sesión autenticada en la petición actual. La capa web la
/// completa al validar el token y los módulos la consultan para autorizar.
/// </summary>
public interface IContextoUsuario
{
    Usuario? Usuario { get; }

    bool EstaAutenticado { get; }

    void Establecer(Usuario usuario);

    void Limpiar();
}
