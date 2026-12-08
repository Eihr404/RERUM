namespace Rerum.Contracts.Comun;

/// <summary>Error uniforme que devuelve la API.</summary>
public sealed record RespuestaError
{
    public string Codigo { get; init; } = string.Empty;

    public string Mensaje { get; init; } = string.Empty;

    public IReadOnlyList<string> Detalles { get; init; } = [];

    public string? Traza { get; init; }

    public int? Estado { get; init; }

    public IReadOnlyDictionary<string, string[]> Errores { get; init; } = new Dictionary<string, string[]>();
}

/// <summary>Respuesta paginada estándar.</summary>
public sealed record RespuestaPaginada<T>
{
    public IReadOnlyList<T> Elementos { get; init; } = [];

    public int Pagina { get; init; } = 1;

    public int TamanoPagina { get; init; } = 20;

    public int Total { get; init; }

    public int TotalPaginas => TamanoPagina <= 0
        ? 0
        : (Total + TamanoPagina - 1) / TamanoPagina;
}

/// <summary>Parámetros comunes de paginación y búsqueda.</summary>
public record SolicitudPaginacion
{
    public const int TamanoMaximo = 100;

    public int Pagina { get; init; } = 1;

    public int TamanoPagina { get; init; } = 20;

    public string? Buscar { get; init; }

    public int PaginaNormalizada => Math.Max(1, Pagina);

    public int TamanoNormalizado => Math.Clamp(TamanoPagina, 1, TamanoMaximo);
}

/// <summary>Decisión de aprobación o rechazo de una solicitud.</summary>
public sealed record DecisionSolicitudRequest
{
    public bool Aprobada { get; init; }

    public string? Motivo { get; init; }
}
