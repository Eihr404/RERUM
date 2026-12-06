using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de MOVIMIENTO.</summary>
public sealed class MovimientoConfiguracion : IEntityTypeConfiguration<Movimiento>
{
    public void Configure(EntityTypeBuilder<Movimiento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("movimiento", tabla =>
        {
            tabla.HasCheckConstraint("ck_movimiento_tipo", "tipo_movimiento IN ('SALIDA', 'REPOSICION')");
            tabla.HasCheckConstraint(
                "ck_movimiento_estado",
                "estado_aprobacion IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')");
            tabla.HasCheckConstraint("movimiento_mov_cantidad_check", "mov_cantidad >= 0");
        });

        builder.HasKey(movimiento => movimiento.Id).HasName("movimiento_pkey");

        builder.Property(movimiento => movimiento.Id)
            .HasColumnName("id_movimiento")
            .ValueGeneratedOnAdd();

        builder.Property(movimiento => movimiento.IdAdmin)
            .HasColumnName("id_admin")
            .IsRequired();

        builder.Property(movimiento => movimiento.IdTrabajador)
            .HasColumnName("id_trabajador")
            .IsRequired();

        builder.Property(movimiento => movimiento.Tipo)
            .HasColumnName("tipo_movimiento")
            .HasConversion(Conversores.CodigoDb<TipoMovimiento>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'SALIDA'")
            .IsRequired();

        builder.Property(movimiento => movimiento.Cantidad)
            .HasColumnName("mov_cantidad")
            .HasPrecision(10, 2)
            .HasDefaultValueSql("0")
            .IsRequired();

        builder.Property(movimiento => movimiento.FechaHora)
            .HasColumnName("fecha_hora")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(movimiento => movimiento.IdAutoriza)
            .HasColumnName("id_autoriza");

        builder.Property(movimiento => movimiento.EstadoAprobacion)
            .HasColumnName("estado_aprobacion")
            .HasConversion(Conversores.CodigoDb<EstadoAprobacion>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'PENDIENTE'")
            .IsRequired();

        builder.Property(movimiento => movimiento.FechaHoraSolicitud)
            .HasColumnName("fecha_hora_solicitud")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(movimiento => movimiento.FechaHoraAutorizacion)
            .HasColumnName("fecha_hora_autorizacion");

        builder.Property(movimiento => movimiento.MotivoRechazo)
            .HasColumnName("motivo_rechazo")
            .HasColumnType("text");

        builder.HasOne(movimiento => movimiento.Admin)
            .WithMany()
            .HasForeignKey(movimiento => movimiento.IdAdmin)
            .HasConstraintName("movimiento_id_admin_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(movimiento => movimiento.Trabajador)
            .WithMany(trabajador => trabajador.Movimientos)
            .HasForeignKey(movimiento => movimiento.IdTrabajador)
            .HasConstraintName("movimiento_id_trabajador_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(movimiento => movimiento.Autoriza)
            .WithMany()
            .HasForeignKey(movimiento => movimiento.IdAutoriza)
            .HasConstraintName("movimiento_id_autoriza_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(movimiento => movimiento.Detalles)
            .WithOne(detalle => detalle.Movimiento)
            .HasForeignKey(detalle => detalle.IdMovimiento)
            .HasConstraintName("sal_d_prod_id_movimiento_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(movimiento => movimiento.IdAdmin)
            .HasDatabaseName("ix_movimiento_admin");

        builder.HasIndex(movimiento => movimiento.IdTrabajador)
            .HasDatabaseName("ix_movimiento_trabajador");

        builder.HasIndex(movimiento => movimiento.FechaHora)
            .HasDatabaseName("ix_movimiento_fecha");

        builder.HasIndex(movimiento => movimiento.EstadoAprobacion)
            .HasDatabaseName("ix_movimiento_estado");
    }
}

/// <summary>Mapeo de SAL_D_PROD.</summary>
public sealed class DetalleMovimientoConfiguracion : IEntityTypeConfiguration<DetalleMovimiento>
{
    public void Configure(EntityTypeBuilder<DetalleMovimiento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("sal_d_prod", tabla =>
            tabla.HasCheckConstraint("sal_d_prod_cantidad_check", "cantidad > 0"));

        builder.HasKey(detalle => new { detalle.IdMovimiento, detalle.CodigoBarras })
            .HasName("sal_d_prod_pkey");

        builder.Property(detalle => detalle.IdMovimiento)
            .HasColumnName("id_movimiento")
            .ValueGeneratedNever();

        builder.Property(detalle => detalle.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.Property(detalle => detalle.Cantidad)
            .HasColumnName("cantidad")
            .HasPrecision(10, 2)
            .IsRequired();

        builder.HasOne(detalle => detalle.Producto)
            .WithMany()
            .HasForeignKey(detalle => detalle.CodigoBarras)
            .HasConstraintName("sal_d_prod_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
