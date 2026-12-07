using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Rerum.Domain.Entidades;

namespace Rerum.Infrastructure.Persistence;

/// <summary>Contexto de EF Core para el esquema real de RERUM.</summary>
public sealed class RerumDbContext : DbContext
{
    private const string PuntoAuditoria = "rerum_operacion_auditada";
    public RerumDbContext(DbContextOptions<RerumDbContext> options)
        : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<SesionUsuario> Sesiones => Set<SesionUsuario>();

    public DbSet<Auditoria> Auditorias => Set<Auditoria>();

    public DbSet<Configuracion> Configuraciones => Set<Configuracion>();

    public DbSet<AreaProveedor> AreasProveedor => Set<AreaProveedor>();

    public DbSet<AreaTrabajo> AreasTrabajo => Set<AreaTrabajo>();

    public DbSet<CategoriaArea> CategoriasArea => Set<CategoriaArea>();

    public DbSet<EstadoPrestamo> EstadosPrestamo => Set<EstadoPrestamo>();

    public DbSet<Medida> Medidas => Set<Medida>();

    public DbSet<Talla> Tallas => Set<Talla>();

    public DbSet<Trabajador> Trabajadores => Set<Trabajador>();

    public DbSet<Proveedor> Proveedores => Set<Proveedor>();

    public DbSet<Producto> Productos => Set<Producto>();

    public DbSet<CodigoProveedorProducto> CodigosProveedorProducto => Set<CodigoProveedorProducto>();

    public DbSet<FechaProducto> FechasProducto => Set<FechaProducto>();

    public DbSet<MedidaProducto> MedidasProducto => Set<MedidaProducto>();

    public DbSet<TallaProducto> TallasProducto => Set<TallaProducto>();

    public DbSet<Compra> Compras => Set<Compra>();

    public DbSet<DetalleCompra> DetallesCompra => Set<DetalleCompra>();

    public DbSet<Movimiento> Movimientos => Set<Movimiento>();

    public DbSet<DetalleMovimiento> DetallesMovimiento => Set<DetalleMovimiento>();

    public DbSet<Prestamo> Prestamos => Set<Prestamo>();

    public DbSet<DetallePrestamo> DetallesPrestamo => Set<DetallePrestamo>();

    public DbSet<Baja> Bajas => Set<Baja>();

    public DbSet<Documento> Documentos => Set<Documento>();

    public DbSet<Respaldo> Respaldos => Set<Respaldo>();

    public DbSet<Importacion> Importaciones => Set<Importacion>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidarGuardado(acceptAllChangesOnSuccess);
        if (!Database.IsRelational() || !HayAltasAuditables())
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        if (Database.CurrentTransaction is { } existente)
        {
            existente.CreateSavepoint(PuntoAuditoria);
            try
            {
                int resultado = base.SaveChanges(acceptAllChangesOnSuccess);
                existente.ReleaseSavepoint(PuntoAuditoria);
                return resultado;
            }
            catch
            {
                existente.RollbackToSavepoint(PuntoAuditoria);
                existente.ReleaseSavepoint(PuntoAuditoria);
                ChangeTracker.Clear();
                throw;
            }
        }

        using var transaccion = Database.BeginTransaction();
        int cambios = base.SaveChanges(acceptAllChangesOnSuccess);
        transaccion.Commit();
        return cambios;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidarGuardado(acceptAllChangesOnSuccess);
        if (!Database.IsRelational() || !HayAltasAuditables())
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        }

        if (Database.CurrentTransaction is { } existente)
        {
            await existente.CreateSavepointAsync(PuntoAuditoria, cancellationToken).ConfigureAwait(false);
            try
            {
                int resultado = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
                await existente.ReleaseSavepointAsync(PuntoAuditoria, cancellationToken).ConfigureAwait(false);
                return resultado;
            }
            catch
            {
                await existente.RollbackToSavepointAsync(PuntoAuditoria, CancellationToken.None).ConfigureAwait(false);
                await existente.ReleaseSavepointAsync(PuntoAuditoria, CancellationToken.None).ConfigureAwait(false);
                ChangeTracker.Clear();
                throw;
            }
        }

        await using var transaccion = await Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        int cambios = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        await transaccion.CommitAsync(cancellationToken).ConfigureAwait(false);
        return cambios;
    }

    private bool HayAltasAuditables() => ChangeTracker.Entries().Any(entrada => entrada.State == EntityState.Added
        && entrada.Entity is not (Auditoria or SesionUsuario));

    private void ValidarGuardado(bool aceptarCambios)
    {
        if (ChangeTracker.Entries<Auditoria>().Any(entrada => entrada.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Los registros de auditoría solo admiten inserciones.");
        }

        if (!aceptarCambios && HayAltasAuditables())
        {
            throw new InvalidOperationException("Las altas auditadas requieren aceptar los cambios de EF Core al guardar.");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RerumDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // database/01_schema.sql solo declara los índices necesarios. EF agrega
        // un índice por cada clave foránea; se desactiva esa convención.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();

        configurationBuilder
            .Properties<DateTimeOffset>()
            .HaveConversion<ConversorFechaHora>()
            .HaveColumnType("timestamp with time zone");

        configurationBuilder
            .Properties<DateTimeOffset?>()
            .HaveConversion<ConversorFechaHoraOpcional>()
            .HaveColumnType("timestamp with time zone");

        base.ConfigureConventions(configurationBuilder);
    }
}
