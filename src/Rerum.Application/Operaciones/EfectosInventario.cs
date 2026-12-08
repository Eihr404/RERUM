using System.Text.Json;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Operaciones;

internal static class EfectosInventario
{
    public const string ClaveBloqueoActivos = "INVENTARIO_ACTIVOS";
    public const string MotivoCierrePorPerdida = "Cerrado por pérdida";

    public static Task BloquearActivosAsync(IUnidadDeTrabajo unidad, CancellationToken cancellationToken)
        => unidad.BloquearOperacionAsync(ClaveBloqueoActivos, 1, cancellationToken);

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
            unidad.Productos.ActualizarEstado(producto);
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
                unidad.Productos.ActualizarEstado(producto);
            }
        }
    }

    public static async Task<Prestamo?> AplicarBajaLogicaAsync(
        IUnidadDeTrabajo unidad,
        Producto producto,
        int idActor,
        DateTimeOffset fecha,
        CancellationToken cancellationToken)
    {
        if (producto.Estado == EstadoProducto.Baja)
        {
            throw new ReglaNegocioException($"El producto {producto.CodigoBarras} ya está dado de baja.");
        }

        Prestamo? cerrado = null;
        if (producto.Estado == EstadoProducto.Prestado)
        {
            Prestamo? abierto = await unidad.Prestamos
                .ObtenerAbiertoPorProductoAsync(producto.CodigoBarras, cancellationToken)
                .ConfigureAwait(false);

            if (abierto is not null)
            {
                if (abierto.Detalles.Count > 1)
                {
                    throw new ReglaNegocioException(
                        $"El préstamo {abierto.Id} incluye otros activos y no se puede cerrar por la pérdida de "
                        + "uno solo. Esta situación requiere una decisión de la administración.");
                }

                EstadoPrestamo finalizado = await ObtenerEstadoAsync(
                        unidad,
                        EstadoPrestamoCodigo.Finalizado,
                        cancellationToken)
                    .ConfigureAwait(false);
                abierto.IdEstado = finalizado.Id;
                abierto.MotivoRechazo = MotivoCierrePorPerdida;
                unidad.Prestamos.Actualizar(abierto);
                cerrado = abierto;
            }
        }

        if (producto.Tipo == TipoProducto.Consumible
            && await unidad.Productos.ObtenerDetalleAsync(producto.CodigoBarras, cancellationToken).ConfigureAwait(false)
                is { Tallas.Count: > 0 } detalle)
        {
            foreach (var talla in detalle.Tallas)
            {
                await unidad.Productos.AplicarSaldoTallaAsync(producto.CodigoBarras, talla.IdTalla, 0, cancellationToken)
                    .ConfigureAwait(false);
                await unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    Accion = "BAJA_LOGICA_TALLAS",
                    Entidad = "producto",
                    IdEntidad = producto.CodigoBarras,
                    IdUsuario = idActor,
                    FechaHora = fecha,
                    DatosAntes = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(new
                    {
                        cantidadActual = producto.CantidadActual,
                        idTalla = talla.IdTalla,
                        cantidadTalla = talla.CantidadTalla
                    })),
                    DatosDespues = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(new
                    {
                        cantidadActual = 0,
                        idTalla = talla.IdTalla,
                        cantidadTalla = 0
                    }))
                }, cancellationToken).ConfigureAwait(false);
            }
        }

        producto.DarDeBajaLogica();
        unidad.Productos.Actualizar(producto);
        return cerrado;
    }
}
