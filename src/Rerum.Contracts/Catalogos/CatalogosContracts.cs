namespace Rerum.Contracts.Catalogos;

public sealed record AreaProveedorDto
{
    public int Id { get; init; }

    public string Nombre { get; init; } = string.Empty;
}

public sealed record AreaTrabajoDto
{
    public int Id { get; init; }

    public string Nombre { get; init; } = string.Empty;
}

public sealed record CategoriaAreaDto
{
    public int Id { get; init; }

    public string NombreArea { get; init; } = string.Empty;

    public string CodigoPrefijo { get; init; } = string.Empty;
}

public sealed record MedidaDto
{
    public int Id { get; init; }

    public string Nombre { get; init; } = string.Empty;
}

public sealed record TallaDto
{
    public int Id { get; init; }

    public string Nombre { get; init; } = string.Empty;
}

public sealed record EstadoPrestamoDto
{
    public int Id { get; init; }

    public string Codigo { get; init; } = string.Empty;
}

public sealed record TrabajadorDto
{
    public int Id { get; init; }

    public int IdAreaTrabajo { get; init; }

    public string AreaTrabajo { get; init; } = string.Empty;

    public string Identificacion { get; init; } = string.Empty;

    public string Nombres { get; init; } = string.Empty;

    public string Contacto { get; init; } = string.Empty;

    public bool Activo { get; init; }
}

public sealed record ProveedorDto
{
    public int Id { get; init; }

    public int IdAreaProveedor { get; init; }

    public string AreaProveedor { get; init; } = string.Empty;

    public string Codigo { get; init; } = string.Empty;

    public string Nombre { get; init; } = string.Empty;

    public string Telefono { get; init; } = string.Empty;

    public string? CorreoContacto { get; init; }

    public string? Descripcion { get; init; }

    public int? LeadTimeDias { get; init; }
}

public sealed record GuardarAreaRequest
{
    public string Nombre { get; init; } = string.Empty;
}

public sealed record GuardarCategoriaAreaRequest
{
    public string NombreArea { get; init; } = string.Empty;

    public string CodigoPrefijo { get; init; } = string.Empty;
}

public sealed record GuardarTrabajadorRequest
{
    public int IdAreaTrabajo { get; init; }

    public string Identificacion { get; init; } = string.Empty;

    public string Nombres { get; init; } = string.Empty;

    public string Contacto { get; init; } = string.Empty;

    public bool Activo { get; init; } = true;
}

public sealed record GuardarProveedorRequest
{
    public int IdAreaProveedor { get; init; }

    public string Codigo { get; init; } = string.Empty;

    public string Nombre { get; init; } = string.Empty;

    public string Telefono { get; init; } = string.Empty;

    public string? CorreoContacto { get; init; }

    public string? Descripcion { get; init; }

    public int? LeadTimeDias { get; init; }
}

public sealed record GuardarCatalogoSimpleRequest
{
    public string Nombre { get; init; } = string.Empty;
}
