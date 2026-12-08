using Rerum.Application.Compras;
using Rerum.Application.Movimientos;
using Rerum.Application.Productos;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Abstractions;

public interface IUsuarioRepositorio : IRepositorio<Usuario, int>
{
    Task<Usuario?> ObtenerVigenteAsync(int id, CancellationToken cancellationToken = default)
        => ObtenerPorIdAsync(id, cancellationToken);

    Task<Usuario?> ObtenerPorNombreUsuarioAsync(string nombreUsuario, CancellationToken cancellationToken = default);

    Task<bool> ExisteNombreUsuarioAsync(string nombreUsuario, CancellationToken cancellationToken = default);

    Task<Usuario?> ObtenerPresidenteAsync(CancellationToken cancellationToken = default);
}

public interface ISesionRepositorio : IRepositorio<SesionUsuario, Guid>
{
    Task<SesionUsuario?> ObtenerActivaPorUsuarioAsync(int idUsuario, CancellationToken cancellationToken = default);

    Task<SesionUsuario?> ObtenerPorTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task<bool> RegistrarActividadActivaAsync(Guid id, DateTimeOffset ahora,
        DateTimeOffset limiteAbsoluto, DateTimeOffset limiteInactividad, CancellationToken cancellationToken = default);

    Task<bool> CerrarActivaAsync(Guid id, int idUsuario, DateTimeOffset ahora,
        CancellationToken cancellationToken = default);

    Task<int> RevocarActivasAsync(int idUsuario, DateTimeOffset fecha, CancellationToken cancellationToken = default);
}

public interface IConfiguracionRepositorio : IRepositorio<Configuracion, string>
{
    Task<string?> ObtenerValorAsync(string clave, CancellationToken cancellationToken = default);
}

public interface IProductoRepositorio : IRepositorio<Producto, string>
{
    Task<(IReadOnlyList<Producto> Elementos, int Total)> BuscarAsync(
        string? buscar,
        int? idCategoria,
        TipoProducto? tipo,
        EstadoProducto? estado,
        int pagina,
        int tamanoPagina,
        EstadoOperativoProducto? estadoOperativo = null,
        CancellationToken cancellationToken = default);

    Task<bool> ExisteAsync(string codigoBarras, CancellationToken cancellationToken = default);

    Task<string?> ObtenerMotivoRelacionBajaFisicaAsync(string codigoBarras, CancellationToken cancellationToken = default);

    void ActualizarEstado(Producto producto) => Actualizar(producto);

    Task AplicarSaldoTallaAsync(string codigo, int idTalla, int cantidad, CancellationToken ct)
        => throw new NotSupportedException();

    Task RegistrarDatosAdquisicionAsync(Producto producto, DateOnly fecha, string? codigoAlternativo,
        int? medida, IReadOnlyList<CantidadPorTalla> tallas, CancellationToken ct) => throw new NotSupportedException();

    Task<bool> CodigoEsAmbiguoAsync(string codigo, CancellationToken ct) => Task.FromResult(false);

    Task<IReadOnlyList<string>> ListarCodigosAlternosAsync(CancellationToken ct);

    Task<DetalleProducto?> ObtenerDetalleAsync(string codigo, CancellationToken ct)
        => throw new NotSupportedException();
}

public interface ICategoriaAreaRepositorio : IRepositorio<CategoriaArea, int>
{
    Task<int> EditarCatalogoAsync(int id, string nombre, string prefijo, CancellationToken ct) => throw new NotSupportedException();

    Task<bool> ExisteAsync(string nombreArea, string codigoPrefijo, CancellationToken cancellationToken = default);
}

public interface IProveedorRepositorio : IRepositorio<Proveedor, int>
{
    Task<bool> ExisteCodigoAsync(string codigo, CancellationToken cancellationToken = default);
}

public interface ITrabajadorRepositorio : IRepositorio<Trabajador, int>
{
    Task<bool> ExisteIdentificacionAsync(string identificacion, CancellationToken cancellationToken = default);
}

public interface ICompraRepositorio : IRepositorio<Compra, int>
{
    Task<Compra?> ObtenerConDetallesAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Compra>> ListarPendientesAsync(CancellationToken cancellationToken = default);
}

public interface IMovimientoRepositorio : IRepositorio<Movimiento, int>
{
    Task<(IReadOnlyList<Movimiento> Elementos, int Total)> BuscarAsync(FiltroMovimiento filtro, CancellationToken ct)
        => throw new NotSupportedException();

    Task<Movimiento?> ObtenerConDetallesAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Movimiento>> ListarPendientesAsync(CancellationToken cancellationToken = default);
}

public interface IPrestamoRepositorio : IRepositorio<Prestamo, int>
{
    Task<Prestamo?> ObtenerConDetallesAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Prestamo>> ListarPendientesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Prestamo>> ListarAtrasadosAsync(
        DateTimeOffset ahora,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Prestamo>> ListarConDetallesAsync(CancellationToken cancellationToken = default);

    Task<Prestamo?> ObtenerAbiertoPorProductoAsync(
        string codigoBarras,
        CancellationToken cancellationToken = default);
}

public interface IBajaRepositorio : IRepositorio<Baja, int>
{
    Task<IReadOnlyList<Baja>> ListarPendientesAsync(CancellationToken cancellationToken = default);
}

public interface IDocumentoRepositorio : IRepositorio<Documento, int>
{
    Task<IReadOnlyList<Documento>> ListarPorMovimientoAsync(int idMovimiento, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Documento>> ListarPorPrestamoAsync(int idPrestamo, CancellationToken cancellationToken = default);
}

public interface IAuditoriaRepositorio : IRepositorio<Auditoria, long>
{
    Task<IReadOnlyList<Auditoria>> ListarPorEntidadAsync(
        string entidad,
        string idEntidad,
        CancellationToken cancellationToken = default);
}

public interface IRespaldoRepositorio : IRepositorio<Respaldo, int>
{
    Task<int> ObtenerUltimoNumeroAsync(CancellationToken cancellationToken = default);
}

public interface IImportacionRepositorio : IRepositorio<Importacion, int>
{
}

public interface IMedidaRepositorio : IRepositorio<Medida, int>
{
    Task<int> EditarCatalogoAsync(int id, string nombre, CancellationToken ct) => throw new NotSupportedException();

}

public interface ITallaRepositorio : IRepositorio<Talla, int>
{
    Task<int> EditarCatalogoAsync(int id, string nombre, CancellationToken ct) => throw new NotSupportedException();

}

public interface IEstadoPrestamoRepositorio : IRepositorio<EstadoPrestamo, int>
{
    Task<EstadoPrestamo?> ObtenerPorCodigoAsync(string codigo, CancellationToken cancellationToken = default);
}

public interface IAreaProveedorRepositorio : IRepositorio<AreaProveedor, int>
{
}

public interface IAreaTrabajoRepositorio : IRepositorio<AreaTrabajo, int>
{
}
