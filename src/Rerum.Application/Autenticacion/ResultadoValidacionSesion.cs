using Rerum.Domain.Entidades;

namespace Rerum.Application.Autenticacion;

/// <summary>Sesión y usuario asociados a un token válido.</summary>
public sealed record ResultadoValidacionSesion
{
    public SesionUsuario Sesion { get; init; } = null!;

    public Usuario Usuario { get; init; } = null!;
}
