namespace Rerum.Contracts.Comun;

public sealed record AuditoriaDto(
    long Id, int? Actor, string Accion, string Entidad, string? IdEntidad, DateTimeOffset FechaHora,
    string? UsuarioActor = null, int? CuentaAfectada = null, string? UsuarioAfectado = null,
    string? Origen = null);

public sealed record DetalleAuditoriaDto(AuditoriaDto Registro, string? Antes, string? Despues);
