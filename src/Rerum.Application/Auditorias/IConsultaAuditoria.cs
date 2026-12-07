namespace Rerum.Application.Auditorias;

public sealed record FiltroAuditoria(
    DateTimeOffset? Desde, DateTimeOffset? Hasta, int? Actor, string? Accion, string? Entidad, int Pagina, int Tamano,
    string? UsuarioActor = null);

public sealed record RegistroAuditoria(
    long Id, int? Actor, string Accion, string Entidad, string? IdEntidad, DateTimeOffset FechaHora,
    string? UsuarioActor = null, int? CuentaAfectada = null, string? UsuarioAfectado = null)
{
    public bool EsIntentoSinSesion => Accion.Trim().ToUpperInvariant() is "LOGIN_FALLIDO" or "LOGIN_RECHAZADO";
}

public sealed record DetalleRegistroAuditoria(RegistroAuditoria Registro, string? Antes, string? Despues);

public interface IConsultaAuditoria
{
    Task<(IReadOnlyList<RegistroAuditoria> Registros, int Total)> ListarAsync(
        FiltroAuditoria filtro, CancellationToken cancellationToken);

    Task<DetalleRegistroAuditoria?> ObtenerDetalleAsync(long id, CancellationToken cancellationToken);
}
