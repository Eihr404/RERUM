namespace Rerum.Contracts.Aprobaciones;

/// <summary>Resumen de una solicitud pendiente para la bandeja de aprobación.</summary>
public sealed record SolicitudPendienteDto
{
    public string Tipo { get; init; } = string.Empty;

    public int Id { get; init; }

    public string Solicitante { get; init; } = string.Empty;

    public DateTimeOffset FechaHoraSolicitud { get; init; }

    public string Resumen { get; init; } = string.Empty;
}

public sealed record BandejaAprobacionesDto
{
    public IReadOnlyList<SolicitudPendienteDto> Movimientos { get; init; } = [];

    public IReadOnlyList<SolicitudPendienteDto> Prestamos { get; init; } = [];

    public IReadOnlyList<SolicitudPendienteDto> Bajas { get; init; } = [];

    public IReadOnlyList<SolicitudPendienteDto> Compras { get; init; } = [];
}
