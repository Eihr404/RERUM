using Rerum.Domain.Entidades;

namespace Rerum.Application.Autenticacion;

/// <summary>Resultado de un inicio de sesión correcto.</summary>
public sealed record ResultadoLogin
{
    public string Token { get; init; } = string.Empty;

    public Usuario Usuario { get; init; } = null!;
}
