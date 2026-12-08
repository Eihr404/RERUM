using System.Text.Json.Serialization;

namespace Rerum.Contracts.Compras;

public sealed record DetalleCompraDto
{
    public int Id { get; init; }

    public string CodigoBarras { get; init; } = string.Empty;

    public string Producto { get; init; } = string.Empty;

    public decimal Cantidad { get; init; }

    public decimal PrecioUnitario { get; init; }

    public decimal Monto { get; init; }
}

public sealed record CompraDto
{
    public int Id { get; init; }

    public int IdAdmin { get; init; }

    public string Admin { get; init; } = string.Empty;

    public int IdProveedor { get; init; }

    public string Proveedor { get; init; } = string.Empty;

    public decimal Monto { get; init; }

    public DateOnly Fecha { get; init; }

    public int? IdAutoriza { get; init; }

    public string? Autoriza { get; init; }

    public string Estado { get; init; } = string.Empty;

    public DateTimeOffset FechaHoraSolicitud { get; init; }

    public DateTimeOffset? FechaHoraAutorizacion { get; init; }

    public string? MotivoRechazo { get; init; }

    public IReadOnlyList<DetalleCompraDto> Detalles { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DetalleCompraRequest
{
    public string CodigoBarras { get; init; } = string.Empty;

    public decimal Cantidad { get; init; }

    public decimal PrecioUnitario { get; init; }

    public NuevoProductoCompraRequest? ProductoNuevo { get; init; }
}

public sealed record CrearCompraRequest
{
    public int IdProveedor { get; init; }

    public DateOnly Fecha { get; init; }

    public bool ConfirmarAltas { get; init; }

    public IReadOnlyList<DetalleCompraRequest> Detalles { get; init; } = [];
}


public sealed record NuevoProductoCompraRequest(int IdCategoria, string Nombre, string Tipo,
    string? Marca, string? Modelo, string? Serie, decimal StockMinimo, int? LeadTimeDias, string? CodigoProveedor,
    int? IdMedida, IReadOnlyList<CantidadPorTallaRequest>? Tallas);

public sealed record CantidadPorTallaRequest(int IdTalla, int Cantidad);

public sealed record DistribucionDetalleCompraRequest(int IdDetalle, IReadOnlyList<CantidadPorTallaRequest> Tallas);

public sealed record AprobarCompraRequest(IReadOnlyList<DistribucionDetalleCompraRequest>? Distribuciones);
