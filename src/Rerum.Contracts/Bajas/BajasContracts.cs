namespace Rerum.Contracts.Bajas;

public sealed record BajaDto
{
    public int Id { get; init; }

    public int IdAdmin { get; init; }

    public string Admin { get; init; } = string.Empty;

    public string? CodigoBarras { get; init; }

    public string CodigoBarrasSnapshot { get; init; } = string.Empty;

    public string NombreProductoSnapshot { get; init; } = string.Empty;

    public DateTimeOffset? FechaRegistroProducto { get; init; }

    public string? Motivo { get; init; }

    public string? Justificacion { get; init; }

    public DateTimeOffset FechaBaja { get; init; }

    public string Tipo { get; init; } = string.Empty;

    public int? IdAutoriza { get; init; }

    public string? Autoriza { get; init; }

    public string EstadoAprobacion { get; init; } = string.Empty;

    public DateTimeOffset FechaHoraSolicitud { get; init; }

    public DateTimeOffset? FechaHoraAutorizacion { get; init; }

    public string? MotivoRechazo { get; init; }
}

public sealed record CrearBajaRequest
{
    public string? CodigoBarras { get; init; }

    public string Tipo { get; init; } = string.Empty;

    public string? Motivo { get; init; }

    public string? Justificacion { get; init; }
}
