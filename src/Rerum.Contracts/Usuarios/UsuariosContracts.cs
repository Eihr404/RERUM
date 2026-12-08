namespace Rerum.Contracts.Usuarios;

public sealed record UsuarioDto
{
    public int Id { get; init; }

    public string Cedula { get; init; } = string.Empty;

    public string Nombres { get; init; } = string.Empty;

    public string Telefono { get; init; } = string.Empty;

    public string Cargo { get; init; } = string.Empty;

    public string Rol { get; init; } = string.Empty;

    public string Usuario { get; init; } = string.Empty;

    public bool Activo { get; init; }

    public bool DebeCambiarPassword { get; init; }

    public bool EsPresidente { get; init; }

    public bool SoloLectura { get; init; }

    public DateTimeOffset? UltimoAcceso { get; init; }
}

public sealed record CrearUsuarioRequest
{
    public string Cedula { get; init; } = string.Empty;

    public string Nombres { get; init; } = string.Empty;

    public string Telefono { get; init; } = string.Empty;

    public string Cargo { get; init; } = string.Empty;

    public string Rol { get; init; } = string.Empty;

    public string Usuario { get; init; } = string.Empty;

    public string PasswordTemporal { get; init; } = string.Empty;

    public bool EsPresidente { get; init; }
}

public sealed record ActualizarUsuarioRequest
{
    public string Nombres { get; init; } = string.Empty;

    public string Telefono { get; init; } = string.Empty;

    public string Cargo { get; init; } = string.Empty;

    public bool Activo { get; init; } = true;

    public bool SoloLectura { get; init; }

    public bool? EsPresidente { get; init; }
}

public sealed record RestablecerPasswordUsuarioRequest
{
    public string PasswordTemporal { get; init; } = string.Empty;
}

public sealed record TransferirPresidenciaRequest
{
    public int IdDestinatario { get; init; }

    public string PasswordActual { get; init; } = string.Empty;
}

public sealed record CambiarRolUsuarioRequest
{
    public string Rol { get; init; } = string.Empty;

    public bool SoloLectura { get; init; }

    public string PasswordActual { get; init; } = string.Empty;
}

public sealed record CambiarPasswordRequest
{
    public string PasswordActual { get; init; } = string.Empty;

    public string PasswordNueva { get; init; } = string.Empty;
}

public sealed record LoginRequest
{
    public string Usuario { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

public sealed record LoginResponse
{
    public string Token { get; init; } = string.Empty;

    public UsuarioDto Usuario { get; init; } = new();

    public bool DebeCambiarPassword { get; init; }
}

public sealed record SesionDto
{
    public Guid Id { get; init; }

    public int IdUsuario { get; init; }

    public string? Equipo { get; init; }

    public string? DireccionIp { get; init; }

    public DateTimeOffset FechaInicio { get; init; }

    public DateTimeOffset UltimaActividad { get; init; }

    public DateTimeOffset? FechaFin { get; init; }

    public string Estado { get; init; } = string.Empty;
}

public sealed record ConfiguracionDto
{
    public string Clave { get; init; } = string.Empty;

    public string Valor { get; init; } = string.Empty;

    public string? Descripcion { get; init; }

    public DateTimeOffset FechaHora { get; init; }
}

public sealed record ActualizarConfiguracionRequest
{
    public string Valor { get; init; } = string.Empty;
}
