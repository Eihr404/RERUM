namespace Rerum.Application.Operaciones;

public sealed class RecursoNoEncontradoException(string mensaje)
    : Exception(mensaje);

public sealed class AccesoOperacionDenegadoException(string mensaje)
    : Exception(mensaje);

public sealed class ConflictoOperacionException(string mensaje)
    : Exception(mensaje);
