using Rerum.Application.Compras;

namespace Rerum.Application.Aprobaciones;

/// <summary>Consulta y resolución de solicitudes que requieren aprobación.</summary>
public interface IAprobacionesService
{
    Task<BandejaAprobacionesResultado> ListarPendientesAsync(CancellationToken cancellationToken = default);

    Task AprobarMovimientoAsync(int id, IReadOnlyDictionary<string, IReadOnlyList<CantidadPorTalla>> distribuciones,
        CancellationToken ct = default) => throw new NotSupportedException();

    Task ResolverAsync(
        TipoSolicitudAprobacion tipo,
        int idSolicitud,
        bool aprobar,
        string? motivoRechazo = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Solicitud pendiente expuesta por la capa de aplicación.</summary>
public sealed record AprobacionPendiente
{
    public string Tipo { get; init; } = string.Empty;

    public int Id { get; init; }

    public string Solicitante { get; init; } = string.Empty;

    public DateTimeOffset FechaHoraSolicitud { get; init; }

    public string Resumen { get; init; } = string.Empty;
}

/// <summary>Conjunto de solicitudes pendientes organizado por módulo.</summary>
public sealed record BandejaAprobacionesResultado
{
    public IReadOnlyList<AprobacionPendiente> Movimientos { get; init; } = [];

    public IReadOnlyList<AprobacionPendiente> Prestamos { get; init; } = [];

    public IReadOnlyList<AprobacionPendiente> Bajas { get; init; } = [];

    public IReadOnlyList<AprobacionPendiente> Compras { get; init; } = [];
}

/// <summary>Tipos de operación con estado de aprobación persistido.</summary>
public enum TipoSolicitudAprobacion
{
    Compra,
    Movimiento,
    Prestamo,
    Baja
}
