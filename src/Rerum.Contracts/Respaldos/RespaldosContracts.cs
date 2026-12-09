namespace Rerum.Contracts.Respaldos;

public sealed record RespaldoDto
{
    public int Id { get; init; }

    public int Numero { get; init; }

    public string NombreArchivo { get; init; } = string.Empty;

    public string Ruta { get; init; } = string.Empty;

    public DateTimeOffset FechaHora { get; init; }

    public long TamanoBytes { get; init; }

    public int? IdAdmin { get; init; }

    public string? Admin { get; init; }

    public bool Verificado { get; init; }

    public bool Disponible { get; init; } = true;
}

public sealed record VerificacionRespaldoDto
{
    public RespaldoDto Respaldo { get; init; } = new();

    public bool Valido { get; init; }

    public string Mensaje { get; init; } = string.Empty;
}

public sealed record RestauracionPruebaDto
{
    public int IdRespaldo { get; init; }

    public bool Exitosa { get; init; }

    public string BaseDatos { get; init; } = string.Empty;

    public int TablasRestauradas { get; init; }

    public string Mensaje { get; init; } = string.Empty;
}

public sealed record RestaurarRespaldoRequest
{
    public string Confirmacion { get; init; } = string.Empty;
}

public sealed record PoliticaRespaldoDto(
    string HoraLocal, int RetencionDias, bool SecundariaConfigurada, bool EnsayoHabilitado);

public sealed record DiagnosticoRespaldosDto(string[] SinRegistro, string[] SinArchivo, string[] CandidatosRetencion);

public sealed record RestauracionVigenteDto
{
    public RespaldoDto Restaurado { get; init; } = new();

    public RespaldoDto RespaldoPrevio { get; init; } = new();

    public string Mensaje { get; init; } = string.Empty;
}
