using Rerum.Domain.Comun;
using Rerum.Domain.Enums;

namespace Rerum.Domain.Entidades;

/// <summary>Producto consumible o activo del inventario.</summary>
public sealed class Producto
{
    public string CodigoBarras { get; set; } = string.Empty;

    public int IdCategoria { get; set; }

    public CategoriaArea? Categoria { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public TipoProducto Tipo { get; set; } = TipoProducto.Activo;

    public string? Marca { get; set; }

    public string? Modelo { get; set; }

    public string? Serie { get; set; }

    public decimal CantidadActual { get; set; }

    public decimal StockMinimo { get; set; }

    public EstadoOperativoProducto EstadoOperativo { get; set; } = EstadoOperativoProducto.Bueno;

    public string? Imagen { get; set; }

    public int? LeadTimeDias { get; set; }

    public DateTimeOffset FechaRegistro { get; set; } = DateTimeOffset.UtcNow;

    public EstadoProducto Estado { get; set; } = EstadoProducto.Disponible;

    public bool EsActivo => Tipo == TipoProducto.Activo;

    /// <summary>Solo un activo disponible puede prestarse.</summary>
    public bool PuedePrestarse => EsActivo
        && Estado == EstadoProducto.Disponible
        && EstadoOperativo != EstadoOperativoProducto.FueraDeServicio
        && CantidadActual >= 1;

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(CodigoBarras))
        {
            throw new ReglaNegocioException("El código de barras es obligatorio.");
        }

        if (IdCategoria <= 0)
        {
            throw new ReglaNegocioException("La categoría del producto es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(Nombre))
        {
            throw new ReglaNegocioException("El nombre del producto es obligatorio.");
        }

        if (CantidadActual < 0)
        {
            throw new ReglaNegocioException("La cantidad no puede ser negativa.");
        }

        if (StockMinimo < 0)
        {
            throw new ReglaNegocioException("El stock mínimo no puede ser negativo.");
        }

        if (EsActivo && CantidadActual > 1)
        {
            throw new ReglaNegocioException("Un activo representa una sola unidad física.");
        }

        if (LeadTimeDias < 0)
        {
            throw new ReglaNegocioException("El tiempo de entrega no puede ser negativo.");
        }
    }

    /// <summary>Cambia la cantidad validando que no quede negativa ni duplique un activo.</summary>
    public void AjustarCantidad(decimal nuevaCantidad)
    {
        if (nuevaCantidad < 0)
        {
            throw new ReglaNegocioException("La cantidad no puede ser negativa.");
        }

        if (EsActivo && nuevaCantidad > 1)
        {
            throw new ReglaNegocioException("Un activo representa una sola unidad física.");
        }

        CantidadActual = nuevaCantidad;
    }

    public void RegistrarSalida(decimal cantidad)
    {
        if (cantidad <= 0)
        {
            throw new ReglaNegocioException("La cantidad de salida debe ser mayor que cero.");
        }

        if (cantidad > CantidadActual)
        {
            throw new ReglaNegocioException("No hay stock suficiente para la salida.");
        }

        AjustarCantidad(CantidadActual - cantidad);
    }

    public void RegistrarEntrada(decimal cantidad)
    {
        if (cantidad <= 0)
        {
            throw new ReglaNegocioException("La cantidad de entrada debe ser mayor que cero.");
        }

        AjustarCantidad(CantidadActual + cantidad);
    }

    public void MarcarPrestado()
    {
        if (!PuedePrestarse)
        {
            throw new ReglaNegocioException("El producto no está disponible para préstamo.");
        }

        Estado = EstadoProducto.Prestado;
    }

    public void MarcarDisponible()
    {
        if (Estado == EstadoProducto.Baja)
        {
            throw new ReglaNegocioException("Un producto dado de baja no puede volver a estar disponible.");
        }

        Estado = EstadoProducto.Disponible;
    }

    public void DarDeBajaLogica()
    {
        Estado = EstadoProducto.Baja;
        CantidadActual = 0;
    }

    /// <summary>
    /// La baja física solo se permite dentro de las horas configuradas desde
    /// el registro y cuando el producto no tiene relaciones que conservar.
    /// </summary>
    public bool PermiteBajaFisica(DateTimeOffset ahora, int horasPermitidas, bool tieneRelaciones)
    {
        if (horasPermitidas <= 0 || tieneRelaciones || ahora < FechaRegistro)
        {
            return false;
        }

        return (ahora - FechaRegistro).TotalHours <= horasPermitidas;
    }
}

/// <summary>Código alternativo de proveedor para un producto.</summary>
public sealed class CodigoProveedorProducto
{
    public string CodigoProveedor { get; set; } = string.Empty;

    public string CodigoBarras { get; set; } = string.Empty;

    public Producto? Producto { get; set; }
}

/// <summary>Fechas de adquisición, fabricación y caducidad de un producto.</summary>
public sealed class FechaProducto
{
    public int Id { get; set; }

    public string CodigoBarras { get; set; } = string.Empty;

    public Producto? Producto { get; set; }

    public DateOnly Adquisicion { get; set; }

    public DateOnly? Fabricacion { get; set; }

    public DateOnly? Caducidad { get; set; }
}

/// <summary>Unidad de medida asociada a un producto.</summary>
public sealed class MedidaProducto
{
    public int IdMedida { get; set; }

    public Medida? Medida { get; set; }

    public string CodigoBarras { get; set; } = string.Empty;

    public Producto? Producto { get; set; }
}

/// <summary>Cantidad de un producto por talla.</summary>
public sealed class TallaProducto
{
    public int IdTalla { get; set; }

    public Talla? Talla { get; set; }

    public string CodigoBarras { get; set; } = string.Empty;

    public Producto? Producto { get; set; }

    public int CantidadTalla { get; set; }

    public void Validar()
    {
        if (CantidadTalla <= 0)
        {
            throw new ReglaNegocioException("La cantidad por talla debe ser mayor que cero.");
        }
    }
}
