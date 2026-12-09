namespace Rerum.Application.Respaldos;

public sealed record RespaldoResultado(
    int Id,
    int Numero,
    string NombreArchivo,
    string Ruta,
    DateTimeOffset FechaHora,
    long TamanoBytes,
    int? IdAdmin,
    string? Admin,
    bool Verificado)
{
    public bool Disponible { get; init; } = true;
}

public sealed record VerificacionRespaldoResultado(RespaldoResultado Respaldo, bool Valido, string Mensaje);

public sealed record RestauracionVigenteResultado(
    RespaldoResultado Restaurado,
    RespaldoResultado RespaldoPrevio,
    string Mensaje);

public sealed record ResultadoHerramienta(bool Exitoso, string Mensaje);

public sealed record ResultadoRestauracionPrueba(
    bool Exitoso,
    string BaseDatos,
    int TablasRestauradas,
    string Mensaje);

public sealed record RegistroRespaldo(
    int Numero,
    string NombreArchivo,
    string Ruta,
    DateTimeOffset FechaHora,
    long TamanoBytes,
    int? IdAdmin,
    bool Verificado);
