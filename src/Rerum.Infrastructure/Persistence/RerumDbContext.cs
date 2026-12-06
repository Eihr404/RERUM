using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Rerum.Domain.Entidades;

namespace Rerum.Infrastructure.Persistence;

/// <summary>Contexto de EF Core para el esquema real de RERUM.</summary>
public sealed class RerumDbContext : DbContext
{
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
