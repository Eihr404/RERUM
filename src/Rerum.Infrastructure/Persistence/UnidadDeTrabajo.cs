using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Rerum.Application.Abstractions;
using Rerum.Application.Autenticacion;
using Rerum.Domain.Entidades;

namespace Rerum.Infrastructure.Persistence;

/// <summary>Unidad de trabajo que comparte un único DbContext por petición.</summary>
public sealed class UnidadDeTrabajo : IUnidadDeTrabajo
{
    private readonly RerumDbContext _contexto;
    private IDbContextTransaction? _transaccion;
    private IUsuarioRepositorio? _usuarios;
    private ISesionRepositorio? _sesiones;
    private IConfiguracionRepositorio? _configuracion;
    private IProductoRepositorio? _productos;
    private ICategoriaAreaRepositorio? _categoriasArea;
    private IProveedorRepositorio? _proveedores;
    private ITrabajadorRepositorio? _trabajadores;
    private ICompraRepositorio? _compras;
    private IMovimientoRepositorio? _movimientos;
    private IPrestamoRepositorio? _prestamos;
    private IBajaRepositorio? _bajas;
    private IDocumentoRepositorio? _documentos;
    private IAuditoriaRepositorio? _auditoria;
    private IRespaldoRepositorio? _respaldos;
    private IImportacionRepositorio? _importaciones;
    private IMedidaRepositorio? _medidas;
    private ITallaRepositorio? _tallas;
    private IEstadoPrestamoRepositorio? _estadosPrestamo;
    private IAreaProveedorRepositorio? _areasProveedor;
    private IAreaTrabajoRepositorio? _areasTrabajo;

    public UnidadDeTrabajo(RerumDbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    public IUsuarioRepositorio Usuarios => _usuarios ??= new Repositorios.UsuarioRepositorio(_contexto);

    public ISesionRepositorio Sesiones => _sesiones ??= new Repositorios.SesionRepositorio(_contexto);

    public IConfiguracionRepositorio Configuracion
        => _configuracion ??= new Repositorios.ConfiguracionRepositorio(_contexto);

    public IProductoRepositorio Productos => _productos ??= new Repositorios.ProductoRepositorio(_contexto);

    public ICategoriaAreaRepositorio CategoriasArea
        => _categoriasArea ??= new Repositorios.CategoriaAreaRepositorio(_contexto);

    public IProveedorRepositorio Proveedores
        => _proveedores ??= new Repositorios.ProveedorRepositorio(_contexto);

    public ITrabajadorRepositorio Trabajadores
        => _trabajadores ??= new Repositorios.TrabajadorRepositorio(_contexto);

    public ICompraRepositorio Compras => _compras ??= new Repositorios.CompraRepositorio(_contexto);

    public IMovimientoRepositorio Movimientos
        => _movimientos ??= new Repositorios.MovimientoRepositorio(_contexto);

    public IPrestamoRepositorio Prestamos
        => _prestamos ??= new Repositorios.PrestamoRepositorio(_contexto);

    public IBajaRepositorio Bajas => _bajas ??= new Repositorios.BajaRepositorio(_contexto);

    public IDocumentoRepositorio Documentos
        => _documentos ??= new Repositorios.DocumentoRepositorio(_contexto);

    public IAuditoriaRepositorio Auditoria
        => _auditoria ??= new Repositorios.AuditoriaRepositorio(_contexto);

    public IRespaldoRepositorio Respaldos
        => _respaldos ??= new Repositorios.RespaldoRepositorio(_contexto);

    public IImportacionRepositorio Importaciones
        => _importaciones ??= new Repositorios.ImportacionRepositorio(_contexto);

    public IMedidaRepositorio Medidas => _medidas ??= new Repositorios.MedidaRepositorio(_contexto);

    public ITallaRepositorio Tallas => _tallas ??= new Repositorios.TallaRepositorio(_contexto);

    public IEstadoPrestamoRepositorio EstadosPrestamo
        => _estadosPrestamo ??= new Repositorios.EstadoPrestamoRepositorio(_contexto);

    public IAreaProveedorRepositorio AreasProveedor
        => _areasProveedor ??= new Repositorios.AreaProveedorRepositorio(_contexto);

    public IAreaTrabajoRepositorio AreasTrabajo
        => _areasTrabajo ??= new Repositorios.AreaTrabajoRepositorio(_contexto);

    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _contexto.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_sesion_usuario_activa" })
        {
            throw new SesionActivaConcurrenteException(ex);
        }
    }

    public async Task IniciarTransaccionAsync(CancellationToken cancellationToken = default)
    {
        _transaccion ??= await _contexto.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task BloquearOperacionAsync(
        string tipo,
        int idSolicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tipo);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idSolicitud);

        IDbContextTransaction transaccion = _contexto.Database.CurrentTransaction
            ?? throw new InvalidOperationException(
                "El bloqueo de operación requiere una transacción activa.");

        await _contexto.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using DbCommand comando = _contexto.Database.GetDbConnection().CreateCommand();
        comando.Transaction = transaccion.GetDbTransaction();
        comando.CommandText = "SELECT pg_advisory_xact_lock(hashtext(@tipo), @idSolicitud)";

        DbParameter parametroTipo = comando.CreateParameter();
        parametroTipo.ParameterName = "tipo";
        parametroTipo.Value = tipo;
        comando.Parameters.Add(parametroTipo);

        DbParameter parametroId = comando.CreateParameter();
        parametroId.ParameterName = "idSolicitud";
        parametroId.Value = idSolicitud;
        comando.Parameters.Add(parametroId);

        await comando.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task BloquearGestionUsuariosAsync(CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaccion = _contexto.Database.CurrentTransaction
            ?? throw new InvalidOperationException(
                "El bloqueo de gestión de usuarios requiere una transacción activa.");

        await _contexto.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using DbCommand comando = _contexto.Database.GetDbConnection().CreateCommand();
        comando.Transaction = transaccion.GetDbTransaction();
        comando.CommandText = "SELECT pg_advisory_xact_lock(hashtext(@tipo), @id)";

        DbParameter parametroTipo = comando.CreateParameter();
        parametroTipo.ParameterName = "tipo";
        parametroTipo.Value = "ADMINISTRACION_CUENTAS";
        comando.Parameters.Add(parametroTipo);

        DbParameter parametroId = comando.CreateParameter();
        parametroId.ParameterName = "id";
        parametroId.Value = 1;
        comando.Parameters.Add(parametroId);

        await comando.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

        // El middleware de sesión puede haber cargado al Administrador antes
        // de esperar el bloqueo. Refrescar usuarios evita decidir con un
        // estado anterior al de la operación concurrente que acaba de terminar.
        foreach (Usuario usuario in _contexto.ChangeTracker.Entries<Usuario>()
                     .Select(entrada => entrada.Entity)
                     .ToArray())
        {
            await _contexto.Entry(usuario).ReloadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task ConfirmarTransaccionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaccion is null)
        {
            return;
        }

        await _transaccion.CommitAsync(cancellationToken).ConfigureAwait(false);
        await _transaccion.DisposeAsync().ConfigureAwait(false);
        _transaccion = null;
    }

    public async Task RevertirTransaccionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaccion is null)
        {
            return;
        }

        await _transaccion.RollbackAsync(cancellationToken).ConfigureAwait(false);
        await _transaccion.DisposeAsync().ConfigureAwait(false);
        _transaccion = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaccion is not null)
        {
            await _transaccion.DisposeAsync().ConfigureAwait(false);
            _transaccion = null;
        }
    }
}
