namespace Rerum.Application.Usuarios;

public interface IUsuariosAdministracionService
{
    Task<UsuarioAdministrado> ObtenerAsync(
        int idUsuario,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsuarioAdministrado>> ListarAsync(
        FiltroUsuarios filtro,
        CancellationToken cancellationToken = default);

    Task<UsuarioAdministrado> CrearAsync(
        CrearUsuario solicitud,
        CancellationToken cancellationToken = default);

    Task<UsuarioAdministrado> ActualizarAsync(
        int idUsuario,
        ActualizarUsuario solicitud,
        CancellationToken cancellationToken = default);

    Task RestablecerPasswordAsync(
        int idUsuario,
        string passwordTemporal,
        CancellationToken cancellationToken = default);

    Task<UsuarioAdministrado> CambiarRolAsync(
        int idUsuario,
        CambioRolUsuario solicitud,
        CancellationToken cancellationToken = default);

    Task<UsuarioAdministrado> TransferirPresidenciaAsync(
        TransferenciaPresidencia solicitud,
        CancellationToken cancellationToken = default);
}
