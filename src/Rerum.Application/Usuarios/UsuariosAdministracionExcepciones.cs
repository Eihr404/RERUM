namespace Rerum.Application.Usuarios;

public sealed class UsuarioAdministracionNoEncontradoException(int idUsuario)
    : Exception($"No existe la cuenta de usuario {idUsuario}.");

public sealed class UsuarioAdministracionDuplicadoException(string campo)
    : Exception($"Ya existe una cuenta con el valor indicado para {campo}.");

public sealed class ReglaAdministracionUsuariosException(string mensaje)
    : Exception(mensaje);

public sealed class ConfirmacionPresidencialFallidaException()
    : Exception("No se pudo confirmar la identidad del presidente.");
