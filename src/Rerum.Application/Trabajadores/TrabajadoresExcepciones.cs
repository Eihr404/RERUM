namespace Rerum.Application.Trabajadores;

public sealed class TrabajadorNoEncontradoException(int idTrabajador)
    : Exception($"No existe el trabajador {idTrabajador}.");

public sealed class AreaTrabajoNoEncontradaException(int idArea)
    : Exception($"No existe el área de trabajo {idArea}.");

public sealed class TrabajadorDuplicadoException(string mensaje)
    : Exception(mensaje);

public sealed class ReglaTrabajadoresException(string mensaje)
    : Exception(mensaje);

public sealed class TrabajadoresAccesoDenegadoException(string mensaje)
    : Exception(mensaje);
