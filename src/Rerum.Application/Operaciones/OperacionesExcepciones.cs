namespace Rerum.Application.Operaciones;

public sealed class RecursoNoEncontradoException(string mensaje)
    : Exception(mensaje);

public sealed class AccesoOperacionDenegadoException(string mensaje)
    : Exception(mensaje);

public sealed class ConflictoOperacionException(string mensaje, string? codigo = null)
    : Exception(mensaje)
{
    public string? Codigo { get; } = codigo;
}
