namespace Rerum.Contracts.Aprobaciones;

/// <summary>Motivo obligatorio que se conserva al rechazar una solicitud.</summary>
public sealed record MotivoRechazoRequest
{
    public string Motivo { get; init; } = string.Empty;
}
