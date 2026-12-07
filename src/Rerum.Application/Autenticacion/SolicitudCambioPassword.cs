namespace Rerum.Application.Autenticacion;

/// <summary>Datos para cambiar la contraseña de la cuenta autenticada.</summary>
public sealed record SolicitudCambioPassword
{
    public int IdUsuario { get; init; }

    public string PasswordActual { get; init; } = string.Empty;

    public string PasswordNueva { get; init; } = string.Empty;

    public string? Equipo { get; init; }

    public string? DireccionIp { get; init; }
}
