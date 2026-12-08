using Rerum.Contracts.Compras;
using Rerum.Contracts.Documentos;

namespace Rerum.Contracts.Movimientos;

public sealed record DetalleMovimientoDto
{
    public string CodigoBarras { get; init; } = string.Empty;

    public string Producto { get; init; } = string.Empty;

    public decimal Cantidad { get; init; }
}

public sealed record MovimientoDto
{
    public int Id { get; init; }

    public int IdAdmin { get; init; }

    public string Admin { get; init; } = string.Empty;

    public int IdTrabajador { get; init; }

    public string Trabajador { get; init; } = string.Empty;

    public string Tipo { get; init; } = string.Empty;

    public decimal Cantidad { get; init; }

    public DateTimeOffset FechaHora { get; init; }

    public int? IdAutoriza { get; init; }

    public string? Autoriza { get; init; }

    public string EstadoAprobacion { get; init; } = string.Empty;

    public DateTimeOffset FechaHoraSolicitud { get; init; }

    public DateTimeOffset? FechaHoraAutorizacion { get; init; }

    public string? MotivoRechazo { get; init; }

    public IReadOnlyList<DetalleMovimientoDto> Detalles { get; init; } = [];
}

public sealed record DetalleMovimientoRequest
{
    public string CodigoBarras { get; init; } = string.Empty;

    public decimal Cantidad { get; init; }

    public IReadOnlyList<CantidadPorTallaRequest> Tallas { get; init; } = [];
}

public sealed record CrearMovimientoRequest
{
    public int IdTrabajador { get; init; }

    public string Tipo { get; init; } = string.Empty;

    public string? RutaDocumento { get; init; }

    public bool? AutorizarAhora { get; init; }

    public ArchivoDocumentoDto? Archivo { get; init; }

    public IReadOnlyList<DetalleMovimientoRequest> Detalles { get; init; } = [];
}

public sealed record DistribucionMovimientoRequest(string CodigoBarras, IReadOnlyList<CantidadPorTallaRequest> Tallas);
public sealed record AprobarMovimientoRequest(IReadOnlyList<DistribucionMovimientoRequest> Distribuciones);
