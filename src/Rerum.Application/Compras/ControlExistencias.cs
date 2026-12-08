using Rerum.Application.Abstractions;
using Rerum.Application.Catalogos;
using Rerum.Application.Productos;
using Rerum.Domain.Enums;

namespace Rerum.Application.Compras;

public sealed record CantidadPorTalla(int IdTalla, int Cantidad);

internal static class ControlExistencias
{
    internal static async Task ValidarAltaAsync(IUnidadDeTrabajo unidad, TipoProducto tipo, int? medida,
        IReadOnlyList<CantidadPorTalla> tallas, decimal total, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tallas);
        if (medida.HasValue && tallas.Count > 0)
        {
            throw new CampoCatalogoInvalidoException("IdMedida", "Seleccione una unidad de medida o un control por tallas.");
        }

        if (tipo == TipoProducto.Consumible && !medida.HasValue && tallas.Count == 0)
        {
            throw new CampoCatalogoInvalidoException("IdMedida", "Seleccione una unidad de medida o agregue al menos una talla.");
        }

        if (medida is int id)
        {
            var unidadMedida = await unidad.Medidas.ObtenerPorIdAsync(id, ct).ConfigureAwait(false)
                ?? throw new CampoCatalogoInvalidoException("IdMedida", "Seleccione una unidad de medida existente.");
            ValidarUnidadesIndividuales(unidadMedida.Nombre, total);
        }

        var ids = new HashSet<int>();
        long suma = 0;
        foreach (var talla in tallas)
        {
            if (talla.Cantidad <= 0)
            {
                throw new CampoCatalogoInvalidoException("Tallas", "Ingrese cantidades enteras positivas por talla.");
            }

            if (!ids.Add(talla.IdTalla))
            {
                throw new CampoCatalogoInvalidoException("Tallas", "Cada talla debe aparecer una sola vez.");
            }

            if (talla.IdTalla <= 0 || await unidad.Tallas.ObtenerPorIdAsync(talla.IdTalla, ct).ConfigureAwait(false) is null)
            {
                throw new CampoCatalogoInvalidoException("Tallas", "Seleccione tallas existentes en el catálogo.");
            }

            suma += talla.Cantidad;
        }

        if (tallas.Count > 0 && suma != total)
        {
            throw new CampoCatalogoInvalidoException("Cantidad", "La cantidad debe coincidir con la suma de tallas.");
        }
    }

    internal static void ValidarReposicion(DetalleProducto detalle, decimal cantidad)
    {
        if (detalle.Tallas.Count > 0)
        {
            if (detalle.Medidas.Count != 0)
            {
                throw new ControlExistenciasCompraException("modalidad_existencias_incompatible",
                    $"No se puede operar con {detalle.Producto.Nombre} ({detalle.Producto.CodigoBarras}) porque tiene control por talla y por medida a la vez. Solicite una revisión del inventario.");
            }

            long sumaTallas = detalle.Tallas.Sum(talla => (long)talla.CantidadTalla);
            if (detalle.Tallas.Any(talla => talla.CantidadTalla < 0) || sumaTallas != detalle.Producto.CantidadActual)
            {
                decimal diferencia = detalle.Producto.CantidadActual - sumaTallas;
                throw new ControlExistenciasCompraException("control_existencias_inconsistente",
                    $"No se puede registrar la operación de {detalle.Producto.Nombre} ({detalle.Producto.CodigoBarras}) porque las existencias generales ({detalle.Producto.CantidadActual}) no coinciden con la suma por talla ({sumaTallas}); diferencia: {diferencia}. Solicite una revisión del inventario.");
            }

            if (cantidad <= 0 || decimal.Truncate(cantidad) != cantidad)
            {
                throw new CampoCatalogoInvalidoException("Cantidad", "La compra por tallas requiere una cantidad entera positiva.");
            }

            return;
        }

        if (detalle.Medidas.Count == 0)
        {
            throw new ControlExistenciasCompraException("modalidad_existencias_ausente",
                $"No se puede operar con {detalle.Producto.Nombre} ({detalle.Producto.CodigoBarras}) porque no hay modalidad de control registrada. Si se agotaron todas sus tallas, el esquema vigente no conserva esa modalidad; se requiere un procedimiento autorizado.");
        }

        if (detalle.Medidas.Count > 1)
        {
            throw new ControlExistenciasCompraException("modalidad_existencias_incompatible",
                $"No se puede operar con {detalle.Producto.Nombre} ({detalle.Producto.CodigoBarras}) porque tiene más de una unidad de medida registrada. Solicite una revisión del inventario.");
        }

        ValidarUnidadesIndividuales(detalle.Medidas[0].Nombre, cantidad);
    }

    private static void ValidarUnidadesIndividuales(string medida, decimal cantidad)
    {
        if (string.Equals(medida, "Unidad", StringComparison.OrdinalIgnoreCase) && decimal.Truncate(cantidad) != cantidad)
        {
            throw new CampoCatalogoInvalidoException("Cantidad", "La medida Unidad requiere una cantidad entera.");
        }
    }
}

public sealed class ControlExistenciasCompraException(string codigo, string mensaje) : Exception(mensaje)
{
    public string Codigo { get; } = codigo;
}
