namespace Rerum.Contracts.Importaciones;

public sealed record PlantillaImportacionDto(byte[] Contenido);

public sealed record ErrorImportacionDto
{
    public int Fila { get; init; }

    public string Columna { get; init; } = string.Empty;

    public string Mensaje { get; init; } = string.Empty;

    public string? Valor { get; init; }
}

public sealed record ImportacionDto
{
    public int Id { get; init; }

    public string NombreArchivo { get; init; } = string.Empty;

    public DateTimeOffset FechaHora { get; init; }

    public int? IdAdmin { get; init; }

    public string? Admin { get; init; }

    public int FilasTotales { get; init; }

    public int FilasOk { get; init; }

    public int FilasError { get; init; }

    public string Estado { get; init; } = string.Empty;

    public IReadOnlyList<ErrorImportacionDto> Errores { get; init; } = [];
}

public sealed record FilaImportableDto(int Fila, string Codigo, string Descripcion, string Area);

public sealed record ResultadoImportacionDto
{
    public ImportacionDto Importacion { get; init; } = new();

    public IReadOnlyList<string> Advertencias { get; init; } = [];
    public IReadOnlyList<FilaImportableDto> FilasValidas { get; init; } = [];
}
