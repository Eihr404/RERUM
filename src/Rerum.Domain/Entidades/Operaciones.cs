using Rerum.Domain.Comun;
using Rerum.Domain.Enums;
using Rerum.Domain.Reglas;

namespace Rerum.Domain.Entidades;

/// <summary>Cabecera de una compra. Es el único medio para ingresar productos nuevos.</summary>
public sealed class Compra
{
    public int Id { get; set; }

    public int IdAdmin { get; set; }

    public Usuario? Admin { get; set; }

    public int IdProveedor { get; set; }

    public Proveedor? Proveedor { get; set; }

    public decimal Monto { get; set; }

    public DateOnly Fecha { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public int? IdAutoriza { get; set; }

    public Usuario? Autoriza { get; set; }

    public EstadoCompra Estado { get; set; } = EstadoCompra.Pendiente;

    public DateTimeOffset FechaHoraSolicitud { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? FechaHoraAutorizacion { get; set; }

    public string? MotivoRechazo { get; set; }

    public ICollection<DetalleCompra> Detalles { get; } = new List<DetalleCompra>();

    public void Validar()
    {
        if (IdAdmin <= 0)
        {
            throw new ReglaNegocioException("La compra debe tener un usuario que la registre.");
        }

        if (IdProveedor <= 0)
        {
            throw new ReglaNegocioException("La compra debe tener un proveedor.");
        }

        if (Monto < 0)
        {
            throw new ReglaNegocioException("El monto de la compra no puede ser negativo.");
        }

        if (Detalles.Count == 0)
        {
            throw new ReglaNegocioException("La compra debe tener al menos un producto.");
        }

        decimal suma = Detalles.Sum(detalle => detalle.Monto);

        if (Math.Abs(suma - Monto) > 0.01m)
        {
            throw new ReglaNegocioException("El monto de la compra no coincide con sus detalles.");
        }
    }

    public void Aprobar(int idAutoriza, DateTimeOffset fecha)
    {
        if (Estado != EstadoCompra.Pendiente)
        {
            throw new ReglaNegocioException("Solo una compra pendiente puede aprobarse.");
        }

        IdAutoriza = idAutoriza;
        Estado = EstadoCompra.Aprobada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = null;
    }

    public void Rechazar(int idAutoriza, string motivo, DateTimeOffset fecha)
    {
        if (Estado != EstadoCompra.Pendiente)
        {
            throw new ReglaNegocioException("Solo una compra pendiente puede rechazarse.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        IdAutoriza = idAutoriza;
        Estado = EstadoCompra.Rechazada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = motivo.Trim();
    }

    public void Anular()
    {
        if (Estado == EstadoCompra.Anulada)
        {
            throw new ReglaNegocioException("La compra ya está anulada.");
        }

        Estado = EstadoCompra.Anulada;
    }
}

/// <summary>Línea de producto de una compra.</summary>
public sealed class DetalleCompra
{
    public int Id { get; set; }

    public int IdCompra { get; set; }

    public Compra? Compra { get; set; }

    public string CodigoBarras { get; set; } = string.Empty;

    public Producto? Producto { get; set; }

    public decimal Cantidad { get; set; }

    public decimal PrecioUnitario { get; set; }

    public decimal Monto
    {
        get => decimal.Round(Cantidad * PrecioUnitario, 2, MidpointRounding.AwayFromZero);
        private set => _ = value;
    }

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(CodigoBarras))
        {
            throw new ReglaNegocioException("El producto de la compra es obligatorio.");
        }

        if (Cantidad <= 0)
        {
            throw new ReglaNegocioException("La cantidad comprada debe ser mayor que cero.");
        }

        if (PrecioUnitario < 0)
        {
            throw new ReglaNegocioException("El precio unitario no puede ser negativo.");
        }
    }
}

/// <summary>Movimiento de salida o reposición de productos.</summary>
public sealed class Movimiento
{
    public int Id { get; set; }

    public int IdAdmin { get; set; }

    public Usuario? Admin { get; set; }

    public int IdTrabajador { get; set; }

    public Trabajador? Trabajador { get; set; }

    public TipoMovimiento Tipo { get; set; } = TipoMovimiento.Salida;

    public decimal Cantidad { get; set; }

    public DateTimeOffset FechaHora { get; set; } = DateTimeOffset.UtcNow;

    public int? IdAutoriza { get; set; }

    public Usuario? Autoriza { get; set; }

    public EstadoAprobacion EstadoAprobacion { get; set; } = EstadoAprobacion.Pendiente;

    public DateTimeOffset FechaHoraSolicitud { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? FechaHoraAutorizacion { get; set; }

    public string? MotivoRechazo { get; set; }

    public ICollection<DetalleMovimiento> Detalles { get; } = new List<DetalleMovimiento>();

    public void Validar()
    {
        if (IdAdmin <= 0)
        {
            throw new ReglaNegocioException("El movimiento debe tener un usuario que lo registre.");
        }

        if (IdTrabajador <= 0)
        {
            throw new ReglaNegocioException("El movimiento debe tener un trabajador.");
        }

        if (Cantidad < 0)
        {
            throw new ReglaNegocioException("La cantidad del movimiento no puede ser negativa.");
        }

        if (Detalles.Count == 0)
        {
            throw new ReglaNegocioException("El movimiento debe tener al menos un producto.");
        }

        decimal suma = Detalles.Sum(detalle => detalle.Cantidad);

        if (Math.Abs(suma - Cantidad) > 0.01m)
        {
            throw new ReglaNegocioException("La cantidad del movimiento no coincide con sus detalles.");
        }
    }

    /// <summary>Un asistente puede reponer stock existente, nunca comprar ni crear productos.</summary>
    public void ValidarPermiso(RolUsuario rol, bool productoExistente)
    {
        if (Tipo == TipoMovimiento.Reposicion)
        {
            ReglasAprobacion.ValidarReposicion(rol, productoExistente);
        }
    }

    public void Aprobar(int idAutoriza, DateTimeOffset fecha)
    {
        if (EstadoAprobacion != EstadoAprobacion.Pendiente)
        {
            throw new ReglaNegocioException("Solo un movimiento pendiente puede aprobarse.");
        }

        IdAutoriza = idAutoriza;
        EstadoAprobacion = EstadoAprobacion.Aprobada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = null;
    }

    public void Rechazar(int idAutoriza, string motivo, DateTimeOffset fecha)
    {
        if (EstadoAprobacion != EstadoAprobacion.Pendiente)
        {
            throw new ReglaNegocioException("Solo un movimiento pendiente puede rechazarse.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        IdAutoriza = idAutoriza;
        EstadoAprobacion = EstadoAprobacion.Rechazada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = motivo.Trim();
    }
}

/// <summary>Producto incluido en un movimiento.</summary>
public sealed class DetalleMovimiento
{
    public int IdMovimiento { get; set; }

    public Movimiento? Movimiento { get; set; }

    public string CodigoBarras { get; set; } = string.Empty;

    public Producto? Producto { get; set; }

    public decimal Cantidad { get; set; }

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(CodigoBarras))
        {
            throw new ReglaNegocioException("El producto del movimiento es obligatorio.");
        }

        if (Cantidad <= 0)
        {
            throw new ReglaNegocioException("La cantidad del detalle debe ser mayor que cero.");
        }
    }
}

/// <summary>Préstamo de uno o varios activos.</summary>
public sealed class Prestamo
{
    public int Id { get; set; }

    public int IdTrabajador { get; set; }

    public Trabajador? Trabajador { get; set; }

    public int IdAdmin { get; set; }

    public Usuario? Admin { get; set; }

    public int IdEstado { get; set; }

    public EstadoPrestamo? Estado { get; set; }

    public DateTimeOffset FechaHoraSalida { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset FechaHoraLimite { get; set; }

    public DateTimeOffset? FechaHoraDevolucion { get; set; }

    public int? IdAutoriza { get; set; }

    public Usuario? Autoriza { get; set; }

    public EstadoAprobacion EstadoAprobacion { get; set; } = EstadoAprobacion.Pendiente;

    public DateTimeOffset FechaHoraSolicitud { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? FechaHoraAutorizacion { get; set; }

    public string? MotivoRechazo { get; set; }

    public ICollection<DetallePrestamo> Detalles { get; } = new List<DetallePrestamo>();

    public bool EstaDevuelto => FechaHoraDevolucion is not null;

    public void Validar()
    {
        if (IdAdmin <= 0)
        {
            throw new ReglaNegocioException("El préstamo debe tener un usuario que lo registre.");
        }

        if (IdTrabajador <= 0)
        {
            throw new ReglaNegocioException("El préstamo debe tener un trabajador.");
        }

        if (IdEstado <= 0)
        {
            throw new ReglaNegocioException("El préstamo debe tener un estado.");
        }

        if (FechaHoraLimite <= FechaHoraSalida)
        {
            throw new ReglaNegocioException("La fecha y hora límite debe ser posterior a la salida.");
        }

        if (Detalles.Count == 0)
        {
            throw new ReglaNegocioException("El préstamo debe incluir al menos un activo.");
        }

        foreach (DetallePrestamo detalle in Detalles)
        {
            detalle.Validar();
        }
    }

    /// <summary>Un préstamo se considera atrasado cuando pasa la hora límite sin devolución.</summary>
    public bool EstaAtrasado(DateTimeOffset ahora) => !EstaDevuelto && ahora > FechaHoraLimite;

    public void Aprobar(int idAutoriza, DateTimeOffset fecha)
    {
        if (EstadoAprobacion != EstadoAprobacion.Pendiente)
        {
            throw new ReglaNegocioException("Solo un préstamo pendiente puede aprobarse.");
        }

        IdAutoriza = idAutoriza;
        EstadoAprobacion = EstadoAprobacion.Aprobada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = null;
    }

    public void Rechazar(int idAutoriza, string motivo, DateTimeOffset fecha)
    {
        if (EstadoAprobacion != EstadoAprobacion.Pendiente)
        {
            throw new ReglaNegocioException("Solo un préstamo pendiente puede rechazarse.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        IdAutoriza = idAutoriza;
        EstadoAprobacion = EstadoAprobacion.Rechazada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = motivo.Trim();
    }

    public void RegistrarDevolucion(DateTimeOffset fecha, int idEstadoFinalizado)
    {
        if (EstaDevuelto)
        {
            throw new ReglaNegocioException("El préstamo ya fue devuelto.");
        }

        if (fecha < FechaHoraSalida)
        {
            throw new ReglaNegocioException("La devolución no puede ser anterior a la salida.");
        }

        FechaHoraDevolucion = fecha;
        IdEstado = idEstadoFinalizado;
    }
}

/// <summary>Activo incluido en un préstamo. Cada activo es una unidad física.</summary>
public sealed class DetallePrestamo
{
    public int IdPrestamo { get; set; }

    public Prestamo? Prestamo { get; set; }

    public string CodigoBarras { get; set; } = string.Empty;

    public Producto? Producto { get; set; }

    public decimal Cantidad { get; set; } = 1;

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(CodigoBarras))
        {
            throw new ReglaNegocioException("El activo del préstamo es obligatorio.");
        }

        if (Cantidad != 1)
        {
            throw new ReglaNegocioException("Cada activo prestado representa una sola unidad física.");
        }

        if (Producto is { EsActivo: false })
        {
            throw new ReglaNegocioException("Solo se pueden prestar activos, no consumibles.");
        }

        if (Producto is not null && !Producto.PuedePrestarse)
        {
            throw new ReglaNegocioException("El activo no está disponible para préstamo.");
        }
    }
}

/// <summary>Baja física o lógica de un producto.</summary>
public sealed class Baja
{
    public int Id { get; set; }

    public int IdAdmin { get; set; }

    public Usuario? Admin { get; set; }

    public string? CodigoBarras { get; set; }

    public Producto? Producto { get; set; }

    public string CodigoBarrasSnapshot { get; set; } = string.Empty;

    public string NombreProductoSnapshot { get; set; } = string.Empty;

    public DateTimeOffset? FechaRegistroProducto { get; set; }

    public string? Motivo { get; set; }

    public string? Justificacion { get; set; }

    public DateTimeOffset FechaBaja { get; set; } = DateTimeOffset.UtcNow;

    public TipoBaja Tipo { get; set; } = TipoBaja.Logica;

    public int? IdAutoriza { get; set; }

    public Usuario? Autoriza { get; set; }

    public EstadoAprobacion EstadoAprobacion { get; set; } = EstadoAprobacion.Pendiente;

    public DateTimeOffset FechaHoraSolicitud { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? FechaHoraAutorizacion { get; set; }

    public string? MotivoRechazo { get; set; }

    public void Validar()
    {
        if (IdAdmin <= 0)
        {
            throw new ReglaNegocioException("La baja debe tener un usuario que la registre.");
        }

        if (string.IsNullOrWhiteSpace(CodigoBarrasSnapshot))
        {
            throw new ReglaNegocioException("La baja debe conservar el código del producto.");
        }

        if (string.IsNullOrWhiteSpace(NombreProductoSnapshot))
        {
            throw new ReglaNegocioException("La baja debe conservar el nombre del producto.");
        }

        if (Tipo == TipoBaja.Fisica && CodigoBarras is not null)
        {
            throw new ReglaNegocioException("La baja física elimina el producto y no puede conservar su referencia.");
        }

        if (Tipo == TipoBaja.Logica && string.IsNullOrWhiteSpace(CodigoBarras))
        {
            throw new ReglaNegocioException("La baja lógica debe conservar el producto.");
        }
    }

    /// <summary>Comprueba la regla de 48 horas y la ausencia de relaciones antes de una baja física.</summary>
    public void ValidarBajaFisica(
        Producto producto,
        DateTimeOffset ahora,
        int horasPermitidas,
        bool tieneRelaciones)
    {
        ArgumentNullException.ThrowIfNull(producto);

        if (Tipo != TipoBaja.Fisica)
        {
            throw new ReglaNegocioException("La validación de baja física solo aplica a una baja física.");
        }

        if (!string.Equals(producto.CodigoBarras, CodigoBarrasSnapshot, StringComparison.Ordinal))
        {
            throw new ReglaNegocioException("El producto no coincide con la baja registrada.");
        }

        if (!producto.PermiteBajaFisica(ahora, horasPermitidas, tieneRelaciones))
        {
            throw new ReglaNegocioException(
                "La baja física solo se permite dentro de las horas configuradas y sin relaciones.");
        }
    }

    public void Aprobar(int idAutoriza, DateTimeOffset fecha)
    {
        if (EstadoAprobacion != EstadoAprobacion.Pendiente)
        {
            throw new ReglaNegocioException("Solo una baja pendiente puede aprobarse.");
        }

        IdAutoriza = idAutoriza;
        EstadoAprobacion = EstadoAprobacion.Aprobada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = null;
    }

    public void Rechazar(int idAutoriza, string motivo, DateTimeOffset fecha)
    {
        if (EstadoAprobacion != EstadoAprobacion.Pendiente)
        {
            throw new ReglaNegocioException("Solo una baja pendiente puede rechazarse.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        IdAutoriza = idAutoriza;
        EstadoAprobacion = EstadoAprobacion.Rechazada;
        FechaHoraAutorizacion = fecha;
        MotivoRechazo = motivo.Trim();
    }
}
