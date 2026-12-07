using Rerum.Application.Abstractions;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Operaciones;

internal static class EfectosInventario
{
    public const string ClaveBloqueoActivos = "INVENTARIO_ACTIVOS";

    public static Task BloquearActivosAsync(IUnidadDeTrabajo unidad, CancellationToken cancellationToken)
        => unidad.BloquearAprobacionAsync(ClaveBloqueoActivos, 1, cancellationToken);

    public static async Task<EstadoPrestamo> ObtenerEstadoAsync(
        IUnidadDeTrabajo unidad,
        EstadoPrestamoCodigo codigo,
        CancellationToken cancellationToken)
    {
        return await unidad.EstadosPrestamo.ObtenerPorCodigoAsync(codigo.ACodigo(), cancellationToken)
                .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"No existe el estado de préstamo {codigo.ACodigo()} en el catálogo ESTADO_PRESTAMO.");
    }

    public static async Task MarcarPrestamoAprobadoAsync(
        IUnidadDeTrabajo unidad,
        Prestamo prestamo,
        CancellationToken cancellationToken)
    {
        foreach (DetallePrestamo detalle in prestamo.Detalles)
        {
            Producto producto = await unidad.Productos.ObtenerPorIdAsync(detalle.CodigoBarras, cancellationToken)
                    .ConfigureAwait(false)
                ?? throw new ReglaNegocioException($"El activo {detalle.CodigoBarras} ya no existe.");

            if (!producto.PuedePrestarse)
            {
                throw new ReglaNegocioException(
                    $"El activo {producto.CodigoBarras} ya no está disponible; otro préstamo se aprobó antes.");
            }

            producto.MarcarPrestado();
            unidad.Productos.Actualizar(producto);
        }
    }

    public static async Task LiberarActivosAsync(
        IUnidadDeTrabajo unidad,
        Prestamo prestamo,
        CancellationToken cancellationToken)
    {
        foreach (DetallePrestamo detalle in prestamo.Detalles)
        {
            Producto? producto = await unidad.Productos.ObtenerPorIdAsync(detalle.CodigoBarras, cancellationToken)
                .ConfigureAwait(false);

            if (producto is { Estado: EstadoProducto.Prestado })
            {
                producto.MarcarDisponible();
                unidad.Productos.Actualizar(producto);
            }
        }
    }
}
