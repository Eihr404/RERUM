using System.Text.Json;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Compras;

public sealed record DistribucionDetalleCompra(int IdDetalle, IReadOnlyList<CantidadPorTalla> Tallas);

public sealed partial class ComprasService
{
    public async Task AprobarConDistribucionAsync(int id, IReadOnlyList<DistribucionDetalleCompra> distribuciones, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        ArgumentNullException.ThrowIfNull(distribuciones);
        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await unidad.BloquearGestionUsuariosAsync(ct).ConfigureAwait(false);
            Usuario actor = await OperadorCompras.ValidarAsync(unidad, identidad, ct).ConfigureAwait(false);
            await unidad.BloquearOperacionAsync("COMPRA", id, ct).ConfigureAwait(false);
            await EfectosInventario.BloquearActivosAsync(unidad, ct).ConfigureAwait(false);
            Compra compra = await DetalleAsync(id, ct).ConfigureAwait(false);
            if (compra.Estado != EstadoCompra.Pendiente)
            {
                throw new ReglaNegocioException("Solo una compra pendiente puede aprobarse.");
            }

            DateTimeOffset fecha = reloj.GetUtcNow();
            await AplicarCompraPendienteAsync(unidad, compra, distribuciones, actor.Id, fecha, ct).ConfigureAwait(false);
            compra.Aprobar(actor.Id, fecha);
            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    internal static Task AplicarCompraPendienteAsync(IUnidadDeTrabajo unidad, Compra compra, CancellationToken ct)
        => AplicarCompraPendienteAsync(unidad, compra, [], compra.IdAutoriza, compra.FechaHoraAutorizacion, ct);

    private static async Task AplicarCompraPendienteAsync(IUnidadDeTrabajo unidad, Compra compra,
        IReadOnlyList<DistribucionDetalleCompra> distribuciones, int? autoriza, DateTimeOffset? fecha, CancellationToken ct)
    {
        await unidad.BloquearOperacionAsync(CatalogosInventarioService.ClaveBloqueo, 1, ct).ConfigureAwait(false);
        var pendientes = new Dictionary<int, IReadOnlyList<CantidadPorTalla>>();
        foreach (var distribucion in distribuciones)
        {
            if (!pendientes.TryAdd(distribucion.IdDetalle, distribucion.Tallas))
            {
                throw ErrorDistribucion("Cada detalle debe tener una sola distribución.");
            }
        }

        var plan = new List<(DetalleCompra Detalle, Producto Producto, CambioTalla[] Cambios)>();
        var codigos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linea in compra.Detalles.OrderBy(item => item.CodigoBarras, StringComparer.Ordinal))
        {
            if (!codigos.Add(linea.CodigoBarras))
            {
                throw ErrorDistribucion("La compra contiene el mismo producto en varios detalles y requiere revisión.");
            }

            var (producto, control) = await ObtenerConsumibleAsync(unidad, linea.CodigoBarras, linea.Cantidad, ct).ConfigureAwait(false);
            ValidarDecimal(linea.Cantidad, "Cantidad", positivo: true);
            ValidarDecimal(producto.CantidadActual + linea.Cantidad, "Existencias");
            bool tieneDistribucion = pendientes.Remove(linea.Id, out var tallas);
            if (control.Tallas.Count == 0)
            {
                if (tieneDistribucion)
                {
                    throw ErrorDistribucion("Los consumibles por medida no admiten distribución por tallas.");
                }

                plan.Add((linea, producto, []));
                continue;
            }

            if (tallas is null)
            {
                throw ErrorDistribucion("Complete la distribución de todos los detalles controlados por talla.");
            }

            var vigentes = control.Tallas.ToDictionary(item => item.IdTalla, item => item.CantidadTalla);
            var cambios = new List<CambioTalla>();
            var ids = new HashSet<int>();
            long total = 0;
            foreach (var talla in tallas)
            {
                if (talla.Cantidad < 0 || !ids.Add(talla.IdTalla) || talla.IdTalla <= 0
                    || await unidad.Tallas.ObtenerPorIdAsync(talla.IdTalla, ct).ConfigureAwait(false) is null)
                {
                    throw ErrorDistribucion("Use tallas del catálogo, sin duplicados y con cantidades enteras no negativas.");
                }

                total += talla.Cantidad;
                if (talla.Cantidad > 0)
                {
                    cambios.Add(new(talla.IdTalla, vigentes.GetValueOrDefault(talla.IdTalla), talla.Cantidad));
                }
            }

            if (total != linea.Cantidad)
            {
                throw ErrorDistribucion("La suma por talla debe coincidir con la cantidad registrada en cada detalle.");
            }

            plan.Add((linea, producto, cambios.ToArray()));
        }

        if (pendientes.Count != 0)
        {
            throw ErrorDistribucion("La distribución incluye detalles que no pertenecen a esta compra.");
        }

        foreach (var (linea, producto, cambios) in plan)
        {
            decimal saldoAnterior = producto.CantidadActual;
            foreach (var cambio in cambios)
            {
                int posterior = checked(cambio.Anterior + cambio.Ingreso);
                await unidad.Productos.AplicarSaldoTallaAsync(producto.CodigoBarras, cambio.Id, posterior, ct).ConfigureAwait(false);
                var antes = new
                {
                    idCompra = compra.Id,
                    idDetalle = linea.Id,
                    idTalla = cambio.Id,
                    cantidadTalla = cambio.Anterior,
                    cantidadActual = saldoAnterior
                };
                var despues = new
                {
                    idCompra = compra.Id,
                    idDetalle = linea.Id,
                    idTalla = cambio.Id,
                    cantidadTalla = posterior,
                    cantidadAdquirida = cambio.Ingreso,
                    cantidadActual = saldoAnterior + linea.Cantidad
                };
                await unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    Accion = "COMPRA_REPOSICION_TALLA",
                    Entidad = "producto",
                    IdEntidad = producto.CodigoBarras,
                    IdUsuario = autoriza,
                    FechaHora = fecha ?? compra.FechaHoraSolicitud,
                    DatosAntes = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(antes)),
                    DatosDespues = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(despues))
                }, ct).ConfigureAwait(false);
            }

            await IngresarConsumibleAsync(unidad, producto, linea.Cantidad, compra.Fecha, ct).ConfigureAwait(false);
        }
    }

    private static CampoCatalogoInvalidoException ErrorDistribucion(string mensaje) => new("Distribuciones", mensaje);

    private sealed record CambioTalla(int Id, int Anterior, int Ingreso);
}
