namespace Rerum.Contracts.Documentos;

public sealed record DocumentoDto
{
    public int Id { get; init; }

    public int? IdMovimiento { get; init; }

    public int? IdPrestamo { get; init; }

    public string NombreArchivo { get; init; } = string.Empty;

    public string Ruta { get; init; } = string.Empty;

    public string Estado { get; init; } = string.Empty;

    public DateTimeOffset? FechaVerificacion { get; init; }

    public string? Descripcion { get; init; }

    public DateTimeOffset FechaRegistro { get; init; }

    public int IdAdmin { get; init; }

    public string Admin { get; init; } = string.Empty;
}

public sealed record CrearDocumentoRequest
{
    public int? IdMovimiento { get; init; }

    public int? IdPrestamo { get; init; }

    public string NombreArchivo { get; init; } = string.Empty;

    public string Ruta { get; init; } = string.Empty;

    public string? Descripcion { get; init; }
}

public sealed record ActualizarRutaDocumentoRequest
{
    public string NombreArchivo { get; init; } = string.Empty;

    public string Ruta { get; init; } = string.Empty;
}

public sealed record ArchivoDocumentoDto(string Nombre, byte[] Contenido, Guid? IdCarga = null);
