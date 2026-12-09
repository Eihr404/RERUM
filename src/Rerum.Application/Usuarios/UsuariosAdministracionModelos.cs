using Rerum.Domain.Enums;

namespace Rerum.Application.Usuarios;

public sealed record FiltroUsuarios(string? Nombre, string? Rol, bool? Activo);

public sealed record UsuarioAdministrado(
    int Id,
    string Cedula,
    string Nombres,
    string Telefono,
    string Cargo,
    RolUsuario Rol,
    string Username,
    bool Activo,
    bool DebeCambiarPassword,
    bool EsPresidente,
    bool SoloLectura,
    DateTimeOffset? UltimoAcceso);

public sealed record CrearUsuario(
    string Cedula,
    string Nombres,
    string Telefono,
    string Cargo,
    string Rol,
    string Username,
    string PasswordTemporal,
    bool EsPresidente);

public sealed record ActualizarUsuario(
    string Nombres,
    string Telefono,
    string Cargo,
    bool Activo,
    bool SoloLectura,
    bool? EsPresidente);

public sealed record TransferenciaPresidencia(int IdDestinatario, string PasswordActual);

public sealed record CambioRolUsuario(string Rol, bool SoloLectura, string PasswordActual);
