namespace Rerum.Application.Bajas;

public sealed record FiltroBajas(
    string? Tipo,
    string? Texto,
    DateOnly? Desde,
    DateOnly? Hasta,
    int? IdAdmin,
    string? EstadoAprobacion);

public sealed record SolicitudBaja(
    string CodigoBarras,
    string? Tipo,
    string? Motivo,
    string? Justificacion);

public sealed record BajaResultado(
    int Id,
    int IdAdmin,
    string Admin,
    string? CodigoBarras,
    string CodigoBarrasSnapshot,
    string NombreProductoSnapshot,
    DateTimeOffset? FechaRegistroProducto,
    string? Motivo,
    string? Justificacion,
    DateTimeOffset FechaBaja,
    string Tipo,
    int? IdAutoriza,
    string? Autoriza,
    string EstadoAprobacion,
    DateTimeOffset FechaHoraSolicitud,
    DateTimeOffset? FechaHoraAutorizacion,
    string? MotivoRechazo);
