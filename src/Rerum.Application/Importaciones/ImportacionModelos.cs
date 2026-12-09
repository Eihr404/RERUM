namespace Rerum.Application.Importaciones;

public sealed record FilaInventarioExcel(
    int Fila,
    string? Id,
    string? Cantidad,
    string? Descripcion,
    string? Area,
    string? Prefijo,
    string? Codigo);

public sealed record ErrorImportacionResultado(int Fila, string Columna, string Mensaje, string? Valor);

public sealed record FilaImportable(int Fila, string Codigo, string Descripcion, string Area);

public sealed record ResultadoImportacion(
    int Id,
    string NombreArchivo,
    DateTimeOffset FechaHora,
    int? IdAdmin,
    string? Admin,
    int FilasTotales,
    int FilasOk,
    int FilasError,
    string Estado,
    IReadOnlyList<ErrorImportacionResultado> Errores,
    IReadOnlyList<string> Advertencias)
{
    public IReadOnlyList<FilaImportable> FilasValidas { get; init; } = [];
}
