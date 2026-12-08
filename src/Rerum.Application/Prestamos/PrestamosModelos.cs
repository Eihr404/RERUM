using Rerum.Application.Operaciones;

namespace Rerum.Application.Prestamos;

public sealed record FiltroPrestamos(
    string? Estado,
    string? EstadoAprobacion,
    int? IdTrabajador,
    string? Codigo,
    DateOnly? Desde,
    DateOnly? Hasta,
    int? IdCategoria);

public sealed record SolicitudPrestamo(
    int IdTrabajador,
    DateTimeOffset? FechaHoraLimite,
    IReadOnlyList<string> Codigos, bool? AutorizarAhora = null, ArchivoDocumental? Archivo = null);

public sealed record DetallePrestamoResultado(string CodigoBarras, string Producto, decimal Cantidad);

public sealed record PrestamoResultado(
    int Id,
    int IdTrabajador,
    string Trabajador,
    int IdAdmin,
    string Admin,
    int IdEstado,
    string EstadoPrestamo,
    DateTimeOffset FechaHoraSalida,
    DateTimeOffset FechaHoraLimite,
    DateTimeOffset? FechaHoraDevolucion,
    int? IdAutoriza,
    string? Autoriza,
    string EstadoAprobacion,
    DateTimeOffset FechaHoraSolicitud,
    DateTimeOffset? FechaHoraAutorizacion,
    string? MotivoRechazo,
    bool EstaAtrasado,
    IReadOnlyList<DetallePrestamoResultado> Detalles);

public sealed record SolicitudDocumentoPrestamo(string NombreArchivo, string Ruta, string? Descripcion);

public sealed record DocumentoResultado(
    int Id,
    int? IdMovimiento,
    int? IdPrestamo,
    string NombreArchivo,
    string Ruta,
    string Estado,
    DateTimeOffset? FechaVerificacion,
    string? Descripcion,
    DateTimeOffset FechaRegistro,
    int IdAdmin,
    string Admin);
