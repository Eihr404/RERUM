using Rerum.Domain.Comun;
using Rerum.Domain.Enums;

namespace Rerum.Domain.Entidades;

/// <summary>Área o departamento de un proveedor.</summary>
public sealed class AreaProveedor
{
    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public ICollection<Proveedor> Proveedores { get; } = new List<Proveedor>();
}

/// <summary>Área o departamento de un trabajador.</summary>
public sealed class AreaTrabajo
{
    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public ICollection<Trabajador> Trabajadores { get; } = new List<Trabajador>();
}

/// <summary>Clasificación de producto por área y prefijo de código.</summary>
public sealed class CategoriaArea
{
    public int Id { get; set; }

    public string NombreArea { get; set; } = string.Empty;

    public string CodigoPrefijo { get; set; } = string.Empty;

    public ICollection<Producto> Productos { get; } = new List<Producto>();

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(NombreArea))
        {
            throw new ReglaNegocioException("El nombre del área es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(CodigoPrefijo))
        {
            throw new ReglaNegocioException("El prefijo del área es obligatorio.");
        }
    }
}

/// <summary>Fila del catálogo ESTADO_PRESTAMO.</summary>
public sealed class EstadoPrestamo
{
    public int Id { get; set; }

    public EstadoPrestamoCodigo Codigo { get; set; }

    public ICollection<Prestamo> Prestamos { get; } = new List<Prestamo>();
}

/// <summary>Unidad de medida de un producto.</summary>
public sealed class Medida
{
    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public ICollection<MedidaProducto> Productos { get; } = new List<MedidaProducto>();
}

/// <summary>Talla de un producto.</summary>
public sealed class Talla
{
    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public ICollection<TallaProducto> Productos { get; } = new List<TallaProducto>();
}
