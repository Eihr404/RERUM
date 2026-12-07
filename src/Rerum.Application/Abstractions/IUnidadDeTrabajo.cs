namespace Rerum.Application.Abstractions;

/// <summary>Agrupa los repositorios y controla la transacción de una operación.</summary>
public interface IUnidadDeTrabajo : IAsyncDisposable
{
    IUsuarioRepositorio Usuarios { get; }

    ISesionRepositorio Sesiones { get; }

    IConfiguracionRepositorio Configuracion { get; }

    IProductoRepositorio Productos { get; }

    ICategoriaAreaRepositorio CategoriasArea { get; }

    IProveedorRepositorio Proveedores { get; }

    ITrabajadorRepositorio Trabajadores { get; }

    ICompraRepositorio Compras { get; }

    IMovimientoRepositorio Movimientos { get; }

    IPrestamoRepositorio Prestamos { get; }

    IBajaRepositorio Bajas { get; }

    IDocumentoRepositorio Documentos { get; }

    IAuditoriaRepositorio Auditoria { get; }

    IRespaldoRepositorio Respaldos { get; }

    IImportacionRepositorio Importaciones { get; }

    IMedidaRepositorio Medidas { get; }

    ITallaRepositorio Tallas { get; }

    IEstadoPrestamoRepositorio EstadosPrestamo { get; }

    IAreaProveedorRepositorio AreasProveedor { get; }

    IAreaTrabajoRepositorio AreasTrabajo { get; }

    Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default);

    Task IniciarTransaccionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Serializa la resolución de una solicitud con la misma clave dentro de
    /// la transacción actual.
    /// </summary>
    Task BloquearAprobacionAsync(
        string tipo,
        int idSolicitud,
        CancellationToken cancellationToken = default);

    /// <summary>Serializa cambios de cuentas que comparten reglas globales.</summary>
    Task BloquearGestionUsuariosAsync(CancellationToken cancellationToken = default);

    Task ConfirmarTransaccionAsync(CancellationToken cancellationToken = default);

    Task RevertirTransaccionAsync(CancellationToken cancellationToken = default);
}
