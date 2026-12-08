using Rerum.Contracts.Documentos;

namespace Rerum.Contracts.Prestamos;

public sealed record DetallePrestamoDto
{
    public string CodigoBarras { get; init; } = string.Empty;

    public string Producto { get; init; } = string.Empty;

    public decimal Cantidad { get; init; }
}

public sealed record PrestamoDto
{
    public int Id { get; init; }

    public int IdTrabajador { get; init; }

    public string Trabajador { get; init; } = string.Empty;

    public int IdAdmin { get; init; }

    public string Admin { get; init; } = string.Empty;

    public int IdEstado { get; init; }

    public string EstadoPrestamo { get; init; } = string.Empty;

    public DateTimeOffset FechaHoraSalida { get; init; }

    public DateTimeOffset FechaHoraLimite { get; init; }

    public DateTimeOffset? FechaHoraDevolucion { get; init; }

    public int? IdAutoriza { get; init; }

    public string? Autoriza { get; init; }

    public string EstadoAprobacion { get; init; } = string.Empty;

    public DateTimeOffset FechaHoraSolicitud { get; init; }

    public DateTimeOffset? FechaHoraAutorizacion { get; init; }

    public string? MotivoRechazo { get; init; }

    public bool EstaAtrasado { get; init; }

    public IReadOnlyList<DetallePrestamoDto> Detalles { get; init; } = [];
}

public sealed record DetallePrestamoRequest
{
    public string CodigoBarras { get; init; } = string.Empty;
}

public sealed record CrearPrestamoRequest
{
    public bool? AutorizarAhora { get; init; }

    public ArchivoDocumentoDto? Archivo { get; init; }

    public int IdTrabajador { get; init; }

    /// <summary>Fecha y hora de devolución distinta a la de 17:30. Opcional.</summary>
    public DateTimeOffset? FechaHoraLimite { get; init; }

    public IReadOnlyList<DetallePrestamoRequest> Detalles { get; init; } = [];
}

public sealed record DevolucionPrestamoRequest
{
    public DateTimeOffset? FechaHora { get; init; }
}
