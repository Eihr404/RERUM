using Rerum.Contracts.Comun;

namespace Rerum.Contracts.Productos;

public sealed record ProductoDto
{
    public string CodigoBarras { get; init; } = string.Empty;

    public int IdCategoria { get; init; }

    public string CategoriaArea { get; init; } = string.Empty;

    public string Nombre { get; init; } = string.Empty;

    public string Tipo { get; init; } = string.Empty;

    public string? Marca { get; init; }

    public string? Modelo { get; init; }

    public string? Serie { get; init; }

    public decimal CantidadActual { get; init; }

    public decimal StockMinimo { get; init; }

    public string EstadoOperativo { get; init; } = string.Empty;

    public string? Imagen { get; init; }

    public int? LeadTimeDias { get; init; }

    public DateTimeOffset FechaRegistro { get; init; }

    public string Estado { get; init; } = string.Empty;

    public bool EsActivo { get; init; }
}

public sealed record CrearProductoRequest
{
    public string CodigoBarras { get; init; } = string.Empty;

    public int IdCategoria { get; init; }

    public string Nombre { get; init; } = string.Empty;

    public string Tipo { get; init; } = string.Empty;

    public string? Marca { get; init; }

    public string? Modelo { get; init; }

    public string? Serie { get; init; }

    public decimal StockMinimo { get; init; }

    public string EstadoOperativo { get; init; } = string.Empty;

    public string? Imagen { get; init; }

    public int? LeadTimeDias { get; init; }
}

public sealed record ActualizarProductoRequest
{
    public int IdCategoria { get; init; }

    public string Nombre { get; init; } = string.Empty;

    public string? Marca { get; init; }

    public string? Modelo { get; init; }

    public string? Serie { get; init; }

    public decimal StockMinimo { get; init; }

    public string EstadoOperativo { get; init; } = string.Empty;

    public string? Imagen { get; init; }

    public int? LeadTimeDias { get; init; }
}

public sealed record AjusteStockRequest
{
    public decimal Cantidad { get; init; }

    public string? Motivo { get; init; }
}

public sealed record ProductoFiltro : SolicitudPaginacion
{
    public int? IdCategoria { get; init; }

    public string? Tipo { get; init; }

    public string? Estado { get; init; }
}
