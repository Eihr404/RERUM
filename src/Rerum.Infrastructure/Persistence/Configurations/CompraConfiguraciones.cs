using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de COMPRA.</summary>
public sealed class CompraConfiguracion : IEntityTypeConfiguration<Compra>
{
    public void Configure(EntityTypeBuilder<Compra> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("compra", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_compra_estado",
                "estado_compra IN ('PENDIENTE', 'APROBADA', 'RECHAZADA', 'ANULADA')");
            tabla.HasCheckConstraint("compra_comp_monto_check", "comp_monto >= 0");
        });

        builder.HasKey(compra => compra.Id).HasName("compra_pkey");

        builder.Property(compra => compra.Id)
            .HasColumnName("id_compra")
            .ValueGeneratedOnAdd();

        builder.Property(compra => compra.IdAdmin)
            .HasColumnName("id_admin")
            .IsRequired();

        builder.Property(compra => compra.IdProveedor)
            .HasColumnName("id_proveedor")
            .IsRequired();

        builder.Property(compra => compra.Monto)
            .HasColumnName("comp_monto")
            .HasPrecision(10, 2)
            .IsRequired();

        builder.Property(compra => compra.Fecha)
            .HasColumnName("fecha")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(compra => compra.IdAutoriza)
            .HasColumnName("id_autoriza");

        builder.Property(compra => compra.Estado)
            .HasColumnName("estado_compra")
            .HasConversion(Conversores.CodigoDb<EstadoCompra>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'PENDIENTE'")
            .IsRequired();

        builder.Property(compra => compra.FechaHoraSolicitud)
            .HasColumnName("fecha_hora_solicitud")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(compra => compra.FechaHoraAutorizacion)
            .HasColumnName("fecha_hora_autorizacion");

        builder.Property(compra => compra.MotivoRechazo)
            .HasColumnName("motivo_rechazo")
            .HasColumnType("text");

        builder.HasOne(compra => compra.Admin)
            .WithMany()
            .HasForeignKey(compra => compra.IdAdmin)
            .HasConstraintName("compra_id_admin_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(compra => compra.Proveedor)
            .WithMany(proveedor => proveedor.Compras)
            .HasForeignKey(compra => compra.IdProveedor)
            .HasConstraintName("compra_id_proveedor_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(compra => compra.Autoriza)
            .WithMany()
            .HasForeignKey(compra => compra.IdAutoriza)
            .HasConstraintName("compra_id_autoriza_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(compra => compra.Detalles)
            .WithOne(detalle => detalle.Compra)
            .HasForeignKey(detalle => detalle.IdCompra)
            .HasConstraintName("detalle_compra_id_compra_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(compra => compra.IdProveedor)
            .HasDatabaseName("ix_compra_proveedor");

        builder.HasIndex(compra => compra.Estado)
            .HasDatabaseName("ix_compra_estado");

        builder.HasIndex(compra => compra.Fecha)
            .HasDatabaseName("ix_compra_fecha");
    }
}

/// <summary>Mapeo de DETALLE_COMPRA.</summary>
public sealed class DetalleCompraConfiguracion : IEntityTypeConfiguration<DetalleCompra>
{
    public void Configure(EntityTypeBuilder<DetalleCompra> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("detalle_compra", tabla =>
        {
            tabla.HasCheckConstraint("detalle_compra_det_comp_cantidad_check", "det_comp_cantidad > 0");
            tabla.HasCheckConstraint("detalle_compra_precio_unitario_check", "precio_unitario >= 0");
            tabla.HasCheckConstraint("detalle_compra_det_comp_monto_check", "det_comp_monto >= 0");
            tabla.HasCheckConstraint(
                "ck_detalle_compra_monto",
                "abs(det_comp_monto - (det_comp_cantidad * precio_unitario)) <= 0.01");
        });

        builder.HasKey(detalle => detalle.Id).HasName("detalle_compra_pkey");

        builder.Property(detalle => detalle.Id)
            .HasColumnName("id_detalle")
            .ValueGeneratedOnAdd();

        builder.Property(detalle => detalle.IdCompra)
            .HasColumnName("id_compra")
            .IsRequired();

        builder.Property(detalle => detalle.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(detalle => detalle.Cantidad)
            .HasColumnName("det_comp_cantidad")
            .HasPrecision(10, 2)
            .IsRequired();

        builder.Property(detalle => detalle.PrecioUnitario)
            .HasColumnName("precio_unitario")
            .HasPrecision(10, 2)
            .IsRequired();

        builder.Property(detalle => detalle.Monto)
            .HasColumnName("det_comp_monto")
            .HasPrecision(10, 2)
            .IsRequired();

        builder.HasOne(detalle => detalle.Producto)
            .WithMany()
            .HasForeignKey(detalle => detalle.CodigoBarras)
            .HasConstraintName("detalle_compra_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(detalle => detalle.IdCompra)
            .HasDatabaseName("ix_detalle_compra_compra");

        builder.HasIndex(detalle => detalle.CodigoBarras)
            .HasDatabaseName("ix_detalle_compra_producto");
    }
}
