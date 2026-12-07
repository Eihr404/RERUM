using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de PRODUCTO.</summary>
public sealed class ProductoConfiguracion : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("producto", tabla =>
        {
            tabla.HasCheckConstraint("ck_producto_tipo", "tipo IN (TRUE, FALSE)");
            tabla.HasCheckConstraint(
                "ck_producto_estado_operativo",
                "estado_operativo IN ('BUENO', 'REGULAR', 'MALO', 'FUERA_DE_SERVICIO')");
            tabla.HasCheckConstraint(
                "ck_producto_estado",
                "estado IN ('DISPONIBLE', 'PRESTADO', 'BAJA', 'MANTENIMIENTO')");
            tabla.HasCheckConstraint("producto_cantidad_actual_check", "cantidad_actual >= 0");
            tabla.HasCheckConstraint("producto_stock_minimo_check", "stock_minimo >= 0");
            tabla.HasCheckConstraint("producto_lead_time_dias_check", "lead_time_dias IS NULL OR lead_time_dias >= 0");
        });

        builder.HasKey(producto => producto.CodigoBarras).HasName("producto_pkey");

        builder.Property(producto => producto.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.Property(producto => producto.IdCategoria)
            .HasColumnName("id_categoria")
            .IsRequired();

        builder.Property(producto => producto.Nombre)
            .HasColumnName("prod_nombre")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(producto => producto.Tipo)
            .HasColumnName("tipo")
            .HasConversion(Conversores.TipoProductoBooleano())
            .IsRequired();

        builder.Property(producto => producto.Marca)
            .HasColumnName("marca")
            .HasMaxLength(50);

        builder.Property(producto => producto.Modelo)
            .HasColumnName("modelo")
            .HasMaxLength(50);

        builder.Property(producto => producto.Serie)
            .HasColumnName("serie")
            .HasMaxLength(50);

        builder.Property(producto => producto.CantidadActual)
            .HasColumnName("cantidad_actual")
            .HasPrecision(10, 2)
            .HasDefaultValueSql("0")
            .IsRequired();

        builder.Property(producto => producto.StockMinimo)
            .HasColumnName("stock_minimo")
            .HasPrecision(10, 2)
            .HasDefaultValueSql("0")
            .IsRequired();

        builder.Property(producto => producto.EstadoOperativo)
            .HasColumnName("estado_operativo")
            .HasConversion(Conversores.CodigoDb<EstadoOperativoProducto>())
            .HasMaxLength(50)
            .HasDefaultValueSql("'BUENO'")
            .IsRequired();

        builder.Property(producto => producto.Imagen)
            .HasColumnName("imagen")
            .HasMaxLength(500);

        builder.Property(producto => producto.LeadTimeDias)
            .HasColumnName("lead_time_dias");

        builder.Property(producto => producto.FechaRegistro)
            .HasColumnName("fecha_registro")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(producto => producto.Estado)
            .HasColumnName("estado")
            .HasConversion(Conversores.CodigoDb<EstadoProducto>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'DISPONIBLE'")
            .IsRequired();

        builder.HasOne(producto => producto.Categoria)
            .WithMany(categoria => categoria.Productos)
            .HasForeignKey(producto => producto.IdCategoria)
            .HasConstraintName("producto_id_categoria_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(producto => producto.Nombre)
            .HasDatabaseName("ix_producto_nombre");

        builder.HasIndex(producto => producto.IdCategoria)
            .HasDatabaseName("ix_producto_categoria");

        builder.HasIndex(producto => producto.Estado)
            .HasDatabaseName("ix_producto_estado");
    }
}

/// <summary>Mapeo de PRODU_COD_PROV.</summary>
public sealed class CodigoProveedorProductoConfiguracion : IEntityTypeConfiguration<CodigoProveedorProducto>
{
    public void Configure(EntityTypeBuilder<CodigoProveedorProducto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("produ_cod_prov");
        builder.HasKey(codigo => codigo.CodigoProveedor).HasName("produ_cod_prov_pkey");

        builder.Property(codigo => codigo.CodigoProveedor)
            .HasColumnName("codigo_barras_prov")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.Property(codigo => codigo.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .IsRequired();

        builder.HasOne(codigo => codigo.Producto)
            .WithMany()
            .HasForeignKey(codigo => codigo.CodigoBarras)
            .HasConstraintName("produ_cod_prov_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(codigo => codigo.CodigoBarras)
            .HasDatabaseName("ix_produ_cod_prov_producto");
    }
}

/// <summary>Mapeo de FECHA.</summary>
public sealed class FechaProductoConfiguracion : IEntityTypeConfiguration<FechaProducto>
{
    public void Configure(EntityTypeBuilder<FechaProducto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("fecha");
        builder.HasKey(fecha => fecha.Id).HasName("fecha_pkey");

        builder.Property(fecha => fecha.Id)
            .HasColumnName("id_fecha")
            .ValueGeneratedOnAdd();

        builder.Property(fecha => fecha.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(fecha => fecha.Adquisicion)
            .HasColumnName("adquisicion")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(fecha => fecha.Fabricacion)
            .HasColumnName("fabricacion")
            .HasColumnType("date");

        builder.Property(fecha => fecha.Caducidad)
            .HasColumnName("caducidad")
            .HasColumnType("date");

        builder.HasOne(fecha => fecha.Producto)
            .WithMany()
            .HasForeignKey(fecha => fecha.CodigoBarras)
            .HasConstraintName("fecha_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(fecha => fecha.CodigoBarras)
            .HasDatabaseName("ix_fecha_producto");
    }
}

/// <summary>Mapeo de MEDI_D_PROD.</summary>
public sealed class MedidaProductoConfiguracion : IEntityTypeConfiguration<MedidaProducto>
{
    public void Configure(EntityTypeBuilder<MedidaProducto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("medi_d_prod");

        builder.HasKey(medida => new { medida.IdMedida, medida.CodigoBarras })
            .HasName("medi_d_prod_pkey");

        builder.Property(medida => medida.IdMedida)
            .HasColumnName("id_unidad")
            .ValueGeneratedNever();

        builder.Property(medida => medida.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.HasOne(medida => medida.Medida)
            .WithMany(unidad => unidad.Productos)
            .HasForeignKey(medida => medida.IdMedida)
            .HasConstraintName("medi_d_prod_id_unidad_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(medida => medida.Producto)
            .WithMany()
            .HasForeignKey(medida => medida.CodigoBarras)
            .HasConstraintName("medi_d_prod_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Mapeo de TALLA_PRODUCTO.</summary>
public sealed class TallaProductoConfiguracion : IEntityTypeConfiguration<TallaProducto>
{
    public void Configure(EntityTypeBuilder<TallaProducto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("talla_producto", tabla =>
            tabla.HasCheckConstraint("talla_producto_cantidad_talla_check", "cantidad_talla > 0"));

        builder.HasKey(talla => new { talla.IdTalla, talla.CodigoBarras })
            .HasName("talla_producto_pkey");

        builder.Property(talla => talla.IdTalla)
            .HasColumnName("id_talla")
            .ValueGeneratedNever();

        builder.Property(talla => talla.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.Property(talla => talla.CantidadTalla)
            .HasColumnName("cantidad_talla")
            .IsRequired();

        builder.HasOne(talla => talla.Talla)
            .WithMany(talla => talla.Productos)
            .HasForeignKey(talla => talla.IdTalla)
            .HasConstraintName("talla_producto_id_talla_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(talla => talla.Producto)
            .WithMany()
            .HasForeignKey(talla => talla.CodigoBarras)
            .HasConstraintName("talla_producto_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
