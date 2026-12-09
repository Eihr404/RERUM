using Rerum.Application.Abstractions;
using Rerum.Application.Compras;
using Rerum.Application.Operaciones;
using Rerum.Application.Productos;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.UnitTests.Autenticacion;
using Rerum.UnitTests.Trabajadores;

namespace Rerum.UnitTests.Operaciones;

internal class RepositorioMemoria<TEntidad, TClave> : IRepositorio<TEntidad, TClave>
    where TEntidad : class
    where TClave : notnull
{
    private readonly Func<TEntidad, TClave> _clave;
    private readonly Func<TEntidad, int>? _idActual;
    private readonly Action<TEntidad, int>? _asignarId;

    public RepositorioMemoria(
        Func<TEntidad, TClave> clave,
        Func<TEntidad, int>? idActual = null,
        Action<TEntidad, int>? asignarId = null)
    {
        _clave = clave;
        _idActual = idActual;
        _asignarId = asignarId;
    }

    protected List<TEntidad> Lista { get; } = [];

    public IReadOnlyList<TEntidad> Elementos => Lista;

    public int Actualizaciones { get; private set; }

    public void Sembrar(TEntidad entidad) => Lista.Add(entidad);

    public Task<TEntidad?> ObtenerPorIdAsync(TClave id, CancellationToken cancellationToken = default)
        => Task.FromResult(Lista.FirstOrDefault(entidad => EqualityComparer<TClave>.Default.Equals(_clave(entidad), id)));

    public Task<IReadOnlyList<TEntidad>> ListarAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<TEntidad>>(Lista.ToArray());

    public Task AgregarAsync(TEntidad entidad, CancellationToken cancellationToken = default)
    {
        if (_idActual is not null && _asignarId is not null && _idActual(entidad) == 0)
        {
            int siguiente = Lista.Count == 0 ? 1 : Lista.Max(_idActual) + 1;
            _asignarId(entidad, siguiente);
        }

        Lista.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(TEntidad entidad) => Actualizaciones++;

    public void Eliminar(TEntidad entidad) => Lista.Remove(entidad);

    public IQueryable<TEntidad> Consultar() => Lista.AsQueryable();
}

internal sealed class ProductosMemoria : RepositorioMemoria<Producto, string>, IProductoRepositorio
{
    public ProductosMemoria()
        : base(producto => producto.CodigoBarras)
    {
    }

    public HashSet<string> ConRelaciones { get; } = new(StringComparer.Ordinal);

    public Task<(IReadOnlyList<Producto> Elementos, int Total)> BuscarAsync(
        string? buscar,
        int? idCategoria,
        TipoProducto? tipo,
        EstadoProducto? estado,
        int pagina,
        int tamanoPagina,
        EstadoOperativoProducto? estadoOperativo = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult<(IReadOnlyList<Producto>, int)>((Lista.ToArray(), Lista.Count));

    public Task<bool> ExisteAsync(string codigoBarras, CancellationToken cancellationToken = default)
        => Task.FromResult(Lista.Any(producto => producto.CodigoBarras == codigoBarras));

    public List<(string Codigo, DateOnly Fecha, string? Alternativo)> Adquisiciones { get; } = [];

    public Task<IReadOnlyList<string>> ListarCodigosAlternosAsync(CancellationToken ct)
        => Task.FromResult<IReadOnlyList<string>>(Adquisiciones.Select(item => item.Alternativo).OfType<string>().ToArray());

    public Dictionary<string, Medida> Unidades { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, IReadOnlyList<CantidadPorTalla>> TallasProducto { get; } = new(StringComparer.Ordinal);

    public async Task<DetalleProducto?> ObtenerDetalleAsync(string codigo, CancellationToken ct)
        => await ObtenerPorIdAsync(codigo, ct) is { } item ? new(item, [],
            Unidades.TryGetValue(codigo, out var medida) ? [medida] : [],
            TallasProducto.TryGetValue(codigo, out var tallas) ? tallas.Select(talla => new TallaProducto
            {
                IdTalla = talla.IdTalla,
                CantidadTalla = talla.Cantidad
            }).ToArray() : [], []) : null;

    public Task AplicarSaldoTallaAsync(string codigo, int idTalla, int cantidad, CancellationToken ct)
    {
        var tallas = TallasProducto.GetValueOrDefault(codigo) ?? [];
        TallasProducto[codigo] = tallas.Where(item => item.IdTalla != idTalla).Concat(cantidad == 0 ? [] : [new(idTalla, cantidad)]).ToArray();
        return Task.CompletedTask;
    }

    public Task RegistrarDatosAdquisicionAsync(Producto producto, DateOnly fecha, string? codigoAlternativo,
        int? medida, IReadOnlyList<CantidadPorTalla> tallas, CancellationToken ct)
    {
        if (medida is int id)
        {
            Unidades[producto.CodigoBarras] = new() { Id = id, Nombre = "Litro" };
        }

        if (tallas.Count > 0)
        {
            TallasProducto[producto.CodigoBarras] = tallas.ToArray();
        }

        Adquisiciones.Add((producto.CodigoBarras, fecha, codigoAlternativo));
        return Task.CompletedTask;
    }

    public Task<string?> ObtenerMotivoRelacionBajaFisicaAsync(string codigoBarras, CancellationToken cancellationToken = default)
        => Task.FromResult(ConRelaciones.Contains(codigoBarras) ? "Tiene una compra asociada que debe conservarse." : null);
}

internal sealed class PrestamosMemoria : RepositorioMemoria<Prestamo, int>, IPrestamoRepositorio
{
    public PrestamosMemoria()
        : base(prestamo => prestamo.Id, prestamo => prestamo.Id, (prestamo, id) => prestamo.Id = id)
    {
    }

    public Task<Prestamo?> ObtenerConDetallesAsync(int id, CancellationToken cancellationToken = default)
        => ObtenerPorIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<Prestamo>> ListarPendientesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Prestamo>>(
            Lista.Where(prestamo => prestamo.EstadoAprobacion == EstadoAprobacion.Pendiente).ToArray());

    public Task<IReadOnlyList<Prestamo>> ListarAtrasadosAsync(
        DateTimeOffset ahora,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Prestamo>>(
            Lista.Where(prestamo => prestamo.FechaHoraDevolucion is null && prestamo.FechaHoraLimite < ahora).ToArray());

    public Task<IReadOnlyList<Prestamo>> ListarConDetallesAsync(CancellationToken cancellationToken = default)
        => ListarAsync(cancellationToken);

    public Task<Prestamo?> ObtenerAbiertoPorProductoAsync(
        string codigoBarras,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Lista.FirstOrDefault(prestamo =>
            prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada
            && prestamo.FechaHoraDevolucion is null
            && prestamo.IdEstado != EstadosPrestamoMemoria.IdFinalizado
            && prestamo.Detalles.Any(detalle => detalle.CodigoBarras == codigoBarras)));
}

internal sealed class BajasMemoria : RepositorioMemoria<Baja, int>, IBajaRepositorio
{
    public BajasMemoria()
        : base(baja => baja.Id, baja => baja.Id, (baja, id) => baja.Id = id)
    {
    }

    public Task<IReadOnlyList<Baja>> ListarPendientesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Baja>>(
            Lista.Where(baja => baja.EstadoAprobacion == EstadoAprobacion.Pendiente).ToArray());
}

internal sealed class DocumentosMemoria : RepositorioMemoria<Documento, int>, IDocumentoRepositorio
{
    public DocumentosMemoria()
        : base(documento => documento.Id, documento => documento.Id, (documento, id) => documento.Id = id)
    {
    }

    public Task<IReadOnlyList<Documento>> ListarPorMovimientoAsync(
        int idMovimiento,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Documento>>(
            Lista.Where(documento => documento.IdMovimiento == idMovimiento).ToArray());

    public Task<IReadOnlyList<Documento>> ListarPorPrestamoAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Documento>>(
            Lista.Where(documento => documento.IdPrestamo == idPrestamo).ToArray());
}

internal sealed class RespaldosMemoria : RepositorioMemoria<Respaldo, int>, IRespaldoRepositorio
{
    public RespaldosMemoria()
        : base(respaldo => respaldo.Id, respaldo => respaldo.Id, (respaldo, id) => respaldo.Id = id)
    {
    }

    public Task<int> ObtenerUltimoNumeroAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Lista.Count == 0 ? 0 : Lista.Max(respaldo => respaldo.Numero));
}

internal sealed class ImportacionesMemoria : RepositorioMemoria<Importacion, int>, IImportacionRepositorio
{
    public ImportacionesMemoria()
        : base(importacion => importacion.Id, importacion => importacion.Id, (importacion, id) => importacion.Id = id)
    {
    }
}

internal sealed class ConfiguracionMemoria : RepositorioMemoria<Configuracion, string>, IConfiguracionRepositorio
{
    public ConfiguracionMemoria()
        : base(configuracion => configuracion.Clave)
    {
    }

    public Task<string?> ObtenerValorAsync(string clave, CancellationToken cancellationToken = default)
        => Task.FromResult(Lista.FirstOrDefault(configuracion => configuracion.Clave == clave)?.Valor);
}

internal sealed class CategoriasMemoria : RepositorioMemoria<CategoriaArea, int>, ICategoriaAreaRepositorio
{
    public CategoriasMemoria()
        : base(categoria => categoria.Id, categoria => categoria.Id, (categoria, id) => categoria.Id = id)
    {
    }

    public Task<bool> ExisteAsync(
        string nombreArea,
        string codigoPrefijo,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Lista.Any(categoria =>
            categoria.NombreArea == nombreArea && categoria.CodigoPrefijo == codigoPrefijo));
}

internal sealed class EstadosPrestamoMemoria : RepositorioMemoria<EstadoPrestamo, int>, IEstadoPrestamoRepositorio
{
    public const int IdPendiente = 1;
    public const int IdFinalizado = 2;
    public const int IdAtrasado = 3;

    public EstadosPrestamoMemoria()
        : base(estado => estado.Id)
    {
        Sembrar(new EstadoPrestamo { Id = IdPendiente, Codigo = EstadoPrestamoCodigo.Pendiente });
        Sembrar(new EstadoPrestamo { Id = IdFinalizado, Codigo = EstadoPrestamoCodigo.Finalizado });
        Sembrar(new EstadoPrestamo { Id = IdAtrasado, Codigo = EstadoPrestamoCodigo.Atrasado });
    }

    public Task<EstadoPrestamo?> ObtenerPorCodigoAsync(string codigo, CancellationToken cancellationToken = default)
        => Task.FromResult(Lista.FirstOrDefault(estado =>
            string.Equals(Rerum.Domain.Comun.EnumDb.ACodigo(estado.Codigo), codigo, StringComparison.Ordinal)));
}

internal sealed class ProveedoresMemoria() : RepositorioMemoria<Proveedor, int>(
    item => item.Id, item => item.Id, (item, id) => item.Id = id), IProveedorRepositorio
{
    public Task<bool> ExisteCodigoAsync(string codigo, CancellationToken cancellationToken = default)
        => Task.FromResult(Elementos.Any(item => item.Codigo == codigo));
}

internal sealed class ComprasMemoria() : RepositorioMemoria<Compra, int>(
    item => item.Id, item => item.Id, (item, id) => item.Id = id), ICompraRepositorio
{
    public Task<Compra?> ObtenerConDetallesAsync(int id, CancellationToken cancellationToken = default)
        => ObtenerPorIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<Compra>> ListarPendientesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Compra>>(Elementos.Where(item => item.Estado == EstadoCompra.Pendiente).ToArray());
}

internal sealed class MovimientosMemoria() : RepositorioMemoria<Movimiento, int>(item => item.Id,
    item => item.Id, (item, id) => item.Id = id), IMovimientoRepositorio
{
    public Task<Movimiento?> ObtenerConDetallesAsync(int id, CancellationToken cancellationToken = default)
        => ObtenerPorIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<Movimiento>> ListarPendientesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Movimiento>>(Elementos.Where(item => item.EstadoAprobacion == EstadoAprobacion.Pendiente).ToArray());
}

internal sealed class MedidasMemoria() : RepositorioMemoria<Medida, int>(item => item.Id), IMedidaRepositorio;

internal sealed class TallasMemoria() : RepositorioMemoria<Talla, int>(item => item.Id), ITallaRepositorio;

internal sealed class UnidadDeTrabajoOperaciones : IUnidadDeTrabajo
{
    public UsuarioRepositorioFalso Usuarios { get; } = new();

    public TrabajadorRepositorioFalso Trabajadores { get; } = new();

    public ProductosMemoria Productos { get; } = new();

    public PrestamosMemoria Prestamos { get; } = new();

    public BajasMemoria Bajas { get; } = new();

    public DocumentosMemoria Documentos { get; } = new();

    public RespaldosMemoria Respaldos { get; } = new();

    public ImportacionesMemoria Importaciones { get; } = new();

    public ConfiguracionMemoria Configuracion { get; } = new();

    public CategoriasMemoria CategoriasArea { get; } = new();

    public EstadosPrestamoMemoria EstadosPrestamo { get; } = new();

    public int Guardados { get; private set; }

    public int? FalloEnGuardado { get; set; }

    public int Confirmaciones { get; private set; }

    public int Reversiones { get; private set; }

    public List<string> Bloqueos { get; } = [];

    IUsuarioRepositorio IUnidadDeTrabajo.Usuarios => Usuarios;

    ITrabajadorRepositorio IUnidadDeTrabajo.Trabajadores => Trabajadores;

    IProductoRepositorio IUnidadDeTrabajo.Productos => Productos;

    IPrestamoRepositorio IUnidadDeTrabajo.Prestamos => Prestamos;

    IBajaRepositorio IUnidadDeTrabajo.Bajas => Bajas;

    IDocumentoRepositorio IUnidadDeTrabajo.Documentos => Documentos;

    IRespaldoRepositorio IUnidadDeTrabajo.Respaldos => Respaldos;

    IImportacionRepositorio IUnidadDeTrabajo.Importaciones => Importaciones;

    IConfiguracionRepositorio IUnidadDeTrabajo.Configuracion => Configuracion;

    ICategoriaAreaRepositorio IUnidadDeTrabajo.CategoriasArea => CategoriasArea;

    IEstadoPrestamoRepositorio IUnidadDeTrabajo.EstadosPrestamo => EstadosPrestamo;

    public ISesionRepositorio Sesiones => throw new NotSupportedException();

    public ProveedoresMemoria Proveedores { get; } = new();

    IProveedorRepositorio IUnidadDeTrabajo.Proveedores => Proveedores;

    public ComprasMemoria Compras { get; } = new();

    ICompraRepositorio IUnidadDeTrabajo.Compras => Compras;

    public MovimientosMemoria Movimientos { get; } = new();
    IMovimientoRepositorio IUnidadDeTrabajo.Movimientos => Movimientos;

    public AuditoriaRepositorioFalso Auditoria { get; } = new();

    IAuditoriaRepositorio IUnidadDeTrabajo.Auditoria => Auditoria;

    public MedidasMemoria Medidas { get; } = new();
    IMedidaRepositorio IUnidadDeTrabajo.Medidas => Medidas;

    public TallasMemoria Tallas { get; } = new();
    ITallaRepositorio IUnidadDeTrabajo.Tallas => Tallas;

    public IAreaProveedorRepositorio AreasProveedor => throw new NotSupportedException();

    public IAreaTrabajoRepositorio AreasTrabajo => throw new NotSupportedException();

    public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        Guardados++;
        if (FalloEnGuardado == Guardados)
        {
            throw new InvalidOperationException("Fallo simulado de persistencia.");
        }

        return Task.FromResult(0);
    }

    public Task IniciarTransaccionAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task BloquearOperacionAsync(
        string tipo,
        int idSolicitud,
        CancellationToken cancellationToken = default)
    {
        Bloqueos.Add($"{tipo}:{idSolicitud}");
        return Task.CompletedTask;
    }

    public Task BloquearGestionUsuariosAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task ConfirmarTransaccionAsync(CancellationToken cancellationToken = default)
    {
        Confirmaciones++;
        return Task.CompletedTask;
    }

    public Task RevertirTransaccionAsync(CancellationToken cancellationToken = default)
    {
        Reversiones++;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed class ContextoUsuarioPrueba(Usuario usuario) : IContextoUsuario
{
    public Usuario? Usuario { get; private set; } = usuario;

    public bool EstaAutenticado => Usuario is not null;

    public void Establecer(Usuario nuevo) => Usuario = nuevo;

    public void Limpiar() => Usuario = null;
}

internal sealed class RelojPrueba(DateTimeOffset inicial) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = inicial;

    public override DateTimeOffset GetUtcNow() => Ahora;
}

internal sealed class ComprobadorArchivosFalso : IComprobadorArchivos
{
    public HashSet<string> Existentes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, long> Tamanos { get; } = new(StringComparer.OrdinalIgnoreCase);

    public long? Libre { get; set; } = long.MaxValue;

    public List<string> CarpetasCreadas { get; } = [];

    public bool Existe(string ruta) => Existentes.Contains(Path.GetFullPath(ruta));

    public long Tamano(string ruta)
        => Tamanos.TryGetValue(Path.GetFullPath(ruta), out long tamano) ? tamano : 0;

    public long? EspacioLibre(string carpeta) => Libre;

    public void AsegurarCarpeta(string carpeta) => CarpetasCreadas.Add(carpeta);

    public void Agregar(string ruta, long tamano = 1024)
    {
        string completa = Path.GetFullPath(ruta);
        Existentes.Add(completa);
        Tamanos[completa] = tamano;
    }
}

internal static class DatosOperaciones
{
    public static Usuario Cuenta(
        int id,
        RolUsuario rol,
        bool soloLectura = false,
        bool presidente = false)
        => new()
        {
            Id = id,
            Cedula = $"01020304{id:00}",
            Username = $"usuario{id}",
            Nombres = rol == RolUsuario.Admin ? $"Admin {id}" : $"Asistente {id}",
            Rol = rol,
            PasswordHash = "hash",
            Activo = true,
            SoloLectura = soloLectura,
            EsPresidente = presidente
        };

    public static Producto Activo(string codigo, string nombre = "Laptop", int idCategoria = 1)
        => new()
        {
            CodigoBarras = codigo,
            IdCategoria = idCategoria,
            Nombre = nombre,
            Tipo = TipoProducto.Activo,
            CantidadActual = 1,
            Estado = EstadoProducto.Disponible,
            EstadoOperativo = EstadoOperativoProducto.Bueno,
            FechaRegistro = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero)
        };

    public static Producto Consumible(string codigo, string nombre = "Detergente")
        => new()
        {
            CodigoBarras = codigo,
            IdCategoria = 1,
            Nombre = nombre,
            Tipo = TipoProducto.Consumible,
            CantidadActual = 10,
            Estado = EstadoProducto.Disponible,
            FechaRegistro = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero)
        };

    public static Trabajador NuevoTrabajador(int id, bool activo = true)
        => new()
        {
            Id = id,
            IdAreaTrabajo = 1,
            Identificacion = $"17000000{id:00}",
            Nombres = $"Trabajador {id}",
            Contacto = "0990000000",
            Activo = activo
        };
}
