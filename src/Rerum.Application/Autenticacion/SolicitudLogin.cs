namespace Rerum.Application.Autenticacion;

/// <summary>Datos que recibe el servidor para iniciar sesión.</summary>
public sealed record SolicitudLogin
{
    public string Usuario { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string? Equipo { get; init; }

    public string? DireccionIp { get; init; }
}
