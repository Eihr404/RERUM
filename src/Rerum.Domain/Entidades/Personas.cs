using Rerum.Domain.Comun;

namespace Rerum.Domain.Entidades;

/// <summary>Persona que recibe o solicita movimientos y préstamos.</summary>
public sealed class Trabajador
{
    public int Id { get; set; }

    public int IdAreaTrabajo { get; set; }

    public AreaTrabajo? AreaTrabajo { get; set; }

    public string Identificacion { get; set; } = string.Empty;

    public string Nombres { get; set; } = string.Empty;

    public string Contacto { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;

    public ICollection<Movimiento> Movimientos { get; } = new List<Movimiento>();

    public ICollection<Prestamo> Prestamos { get; } = new List<Prestamo>();

    public void Validar()
    {
        if (IdAreaTrabajo <= 0)
        {
            throw new ReglaNegocioException("El área de trabajo es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(Identificacion))
        {
            throw new ReglaNegocioException("La identificación del trabajador es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(Nombres))
        {
            throw new ReglaNegocioException("Los nombres del trabajador son obligatorios.");
        }
    }
}

/// <summary>Proveedor de productos.</summary>
public sealed class Proveedor
{
    public int Id { get; set; }

    public int IdAreaProveedor { get; set; }

    public AreaProveedor? AreaProveedor { get; set; }

    public string Codigo { get; set; } = string.Empty;

    public string Nombre { get; set; } = string.Empty;

    public string Telefono { get; set; } = string.Empty;

    public string? CorreoContacto { get; set; }

    public string? Descripcion { get; set; }

    public int? LeadTimeDias { get; set; }

    public ICollection<Compra> Compras { get; } = new List<Compra>();

    public void Validar()
    {
        if (IdAreaProveedor <= 0)
        {
            throw new ReglaNegocioException("El área del proveedor es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(Codigo))
        {
            throw new ReglaNegocioException("El código del proveedor es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(Nombre))
        {
            throw new ReglaNegocioException("El nombre del proveedor es obligatorio.");
        }

        if (LeadTimeDias < 0)
        {
            throw new ReglaNegocioException("El tiempo de entrega no puede ser negativo.");
        }
    }
}
