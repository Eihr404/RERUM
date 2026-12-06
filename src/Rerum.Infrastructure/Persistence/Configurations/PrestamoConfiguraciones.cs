using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de PRESTAMO.</summary>
public sealed class PrestamoConfiguracion : IEntityTypeConfiguration<Prestamo>
{
    public void Configure(EntityTypeBuilder<Prestamo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("prestamo", tabla =>
            tabla.HasCheckConstraint(
                "ck_prestamo_estado",
                "estado_aprobacion IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')"));

        builder.HasKey(prestamo => prestamo.Id).HasName("prestamo_pkey");

        builder.Property(prestamo => prestamo.Id)
            .HasColumnName("id_prestamo")
            .ValueGeneratedOnAdd();

        builder.Property(prestamo => prestamo.IdTrabajador)
            .HasColumnName("id_trabajador")
            .IsRequired();

        builder.Property(prestamo => prestamo.IdAdmin)
            .HasColumnName("id_admin")
            .IsRequired();

        builder.Property(prestamo => prestamo.IdEstado)
            .HasColumnName("id_estado")
            .IsRequired();

        builder.Property(prestamo => prestamo.FechaHoraSalida)
            .HasColumnName("fecha_hora_salida")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(prestamo => prestamo.FechaHoraLimite)
            .HasColumnName("fecha_hora_limite")
            .IsRequired();

        builder.Property(prestamo => prestamo.FechaHoraDevolucion)
            .HasColumnName("fecha_hora_devolucion");

        builder.Property(prestamo => prestamo.IdAutoriza)
            .HasColumnName("id_autoriza");

        builder.Property(prestamo => prestamo.EstadoAprobacion)
            .HasColumnName("estado_aprobacion")
            .HasConversion(Conversores.CodigoDb<EstadoAprobacion>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'PENDIENTE'")
            .IsRequired();

        builder.Property(prestamo => prestamo.FechaHoraSolicitud)
            .HasColumnName("fecha_hora_solicitud")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(prestamo => prestamo.FechaHoraAutorizacion)
            .HasColumnName("fecha_hora_autorizacion");

        builder.Property(prestamo => prestamo.MotivoRechazo)
            .HasColumnName("motivo_rechazo")
            .HasColumnType("text");

        builder.HasOne(prestamo => prestamo.Trabajador)
            .WithMany(trabajador => trabajador.Prestamos)
            .HasForeignKey(prestamo => prestamo.IdTrabajador)
            .HasConstraintName("prestamo_id_trabajador_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(prestamo => prestamo.Admin)
            .WithMany()
            .HasForeignKey(prestamo => prestamo.IdAdmin)
            .HasConstraintName("prestamo_id_admin_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(prestamo => prestamo.Estado)
            .WithMany(estado => estado.Prestamos)
            .HasForeignKey(prestamo => prestamo.IdEstado)
            .HasConstraintName("prestamo_id_estado_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(prestamo => prestamo.Autoriza)
            .WithMany()
            .HasForeignKey(prestamo => prestamo.IdAutoriza)
            .HasConstraintName("prestamo_id_autoriza_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(prestamo => prestamo.Detalles)
            .WithOne(detalle => detalle.Prestamo)
            .HasForeignKey(detalle => detalle.IdPrestamo)
            .HasConstraintName("prest_d_produc_id_prestamo_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(prestamo => prestamo.IdTrabajador)
            .HasDatabaseName("ix_prestamo_trabajador");

        builder.HasIndex(prestamo => prestamo.IdEstado)
            .HasDatabaseName("ix_prestamo_estado");

        builder.HasIndex(prestamo => prestamo.FechaHoraSalida)
            .HasDatabaseName("ix_prestamo_salida");

        builder.HasIndex(prestamo => prestamo.EstadoAprobacion)
            .HasDatabaseName("ix_prestamo_aprobacion");
    }
}

/// <summary>Mapeo de PREST_D_PRODUC.</summary>
public sealed class DetallePrestamoConfiguracion : IEntityTypeConfiguration<DetallePrestamo>
{
    public void Configure(EntityTypeBuilder<DetallePrestamo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("prest_d_produc", tabla =>
            tabla.HasCheckConstraint("prest_d_produc_cantidad_check", "cantidad > 0"));

        builder.HasKey(detalle => new { detalle.IdPrestamo, detalle.CodigoBarras })
            .HasName("prest_d_produc_pkey");

        builder.Property(detalle => detalle.IdPrestamo)
            .HasColumnName("id_prestamo")
            .ValueGeneratedNever();

        builder.Property(detalle => detalle.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.Property(detalle => detalle.Cantidad)
            .HasColumnName("cantidad")
            .HasPrecision(10, 2)
            .HasDefaultValueSql("1")
            .IsRequired();

        builder.HasOne(detalle => detalle.Producto)
            .WithMany()
            .HasForeignKey(detalle => detalle.CodigoBarras)
            .HasConstraintName("prest_d_produc_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
