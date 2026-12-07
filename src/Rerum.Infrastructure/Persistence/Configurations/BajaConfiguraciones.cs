using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de BAJA.</summary>
public sealed class BajaConfiguracion : IEntityTypeConfiguration<Baja>
{
    public void Configure(EntityTypeBuilder<Baja> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("baja", tabla =>
        {
            tabla.HasCheckConstraint("ck_baja_tipo", "tipo_baja IN ('FISICA', 'LOGICA')");
            tabla.HasCheckConstraint(
                "ck_baja_estado",
                "estado_aprobacion IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')");
            tabla.HasCheckConstraint(
                "ck_baja_fisica_sin_producto",
                "tipo_baja <> 'FISICA' OR codigo_barras IS NULL");
            tabla.HasCheckConstraint(
                "ck_baja_logica_con_producto",
                "tipo_baja <> 'LOGICA' OR codigo_barras IS NOT NULL");
        });

        builder.HasKey(baja => baja.Id).HasName("baja_pkey");

        builder.Property(baja => baja.Id)
            .HasColumnName("id_baja")
            .ValueGeneratedOnAdd();

        builder.Property(baja => baja.IdAdmin)
            .HasColumnName("id_admin")
            .IsRequired();

        builder.Property(baja => baja.CodigoBarras)
            .HasColumnName("codigo_barras")
            .HasMaxLength(50);

        builder.Property(baja => baja.CodigoBarrasSnapshot)
            .HasColumnName("codigo_barras_snapshot")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(baja => baja.NombreProductoSnapshot)
            .HasColumnName("nombre_producto_snapshot")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(baja => baja.FechaRegistroProducto)
            .HasColumnName("fecha_registro_producto");

        builder.Property(baja => baja.Motivo)
            .HasColumnName("motivo")
            .HasMaxLength(100);

        builder.Property(baja => baja.Justificacion)
            .HasColumnName("justificacion")
            .HasColumnType("text");

        builder.Property(baja => baja.FechaBaja)
            .HasColumnName("fecha_baja")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(baja => baja.Tipo)
            .HasColumnName("tipo_baja")
            .HasConversion(Conversores.CodigoDb<TipoBaja>())
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(baja => baja.IdAutoriza)
            .HasColumnName("id_autoriza");

        builder.Property(baja => baja.EstadoAprobacion)
            .HasColumnName("estado_aprobacion")
            .HasConversion(Conversores.CodigoDb<EstadoAprobacion>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'PENDIENTE'")
            .IsRequired();

        builder.Property(baja => baja.FechaHoraSolicitud)
            .HasColumnName("fecha_hora_solicitud")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(baja => baja.FechaHoraAutorizacion)
            .HasColumnName("fecha_hora_autorizacion");

        builder.Property(baja => baja.MotivoRechazo)
            .HasColumnName("motivo_rechazo")
            .HasColumnType("text");

        builder.HasOne(baja => baja.Admin)
            .WithMany()
            .HasForeignKey(baja => baja.IdAdmin)
            .HasConstraintName("baja_id_admin_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(baja => baja.Producto)
            .WithMany()
            .HasForeignKey(baja => baja.CodigoBarras)
            .HasConstraintName("baja_codigo_barras_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(baja => baja.Autoriza)
            .WithMany()
            .HasForeignKey(baja => baja.IdAutoriza)
            .HasConstraintName("baja_id_autoriza_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(baja => baja.CodigoBarras)
            .HasDatabaseName("ix_baja_producto");

        builder.HasIndex(baja => baja.FechaBaja)
            .HasDatabaseName("ix_baja_fecha");
    }
}
