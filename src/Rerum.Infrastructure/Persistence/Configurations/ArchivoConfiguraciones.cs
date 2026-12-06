using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de DOCUMENTO.</summary>
public sealed class DocumentoConfiguracion : IEntityTypeConfiguration<Documento>
{
    public void Configure(EntityTypeBuilder<Documento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("documento", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_documento_un_padre",
                "((id_movimiento IS NOT NULL)::INTEGER + (id_prestamo IS NOT NULL)::INTEGER) = 1");
            tabla.HasCheckConstraint("ck_documento_estado", "estado_archivo IN ('DISPONIBLE', 'NO_ENCONTRADO')");
        });

        builder.HasKey(documento => documento.Id).HasName("documento_pkey");

        builder.Property(documento => documento.Id)
            .HasColumnName("id_documento")
            .ValueGeneratedOnAdd();

        builder.Property(documento => documento.IdMovimiento)
            .HasColumnName("id_movimiento");

        builder.Property(documento => documento.IdPrestamo)
            .HasColumnName("id_prestamo");

        builder.Property(documento => documento.NombreArchivo)
            .HasColumnName("nombre_archivo")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(documento => documento.Ruta)
            .HasColumnName("ruta")
            .HasConversion(Conversores.RutaRelativa())
            .HasColumnType("text")
            .IsRequired();

        builder.Property(documento => documento.Estado)
            .HasColumnName("estado_archivo")
            .HasConversion(Conversores.CodigoDb<EstadoArchivo>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'DISPONIBLE'")
            .IsRequired();

        builder.Property(documento => documento.FechaVerificacion)
            .HasColumnName("fecha_verificacion");

        builder.Property(documento => documento.Descripcion)
            .HasColumnName("descripcion")
            .HasMaxLength(300);

        builder.Property(documento => documento.FechaRegistro)
            .HasColumnName("fecha_registro")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(documento => documento.IdAdmin)
            .HasColumnName("id_admin")
            .IsRequired();

        builder.HasOne(documento => documento.Movimiento)
            .WithMany()
            .HasForeignKey(documento => documento.IdMovimiento)
            .HasConstraintName("documento_id_movimiento_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(documento => documento.Prestamo)
            .WithMany()
            .HasForeignKey(documento => documento.IdPrestamo)
            .HasConstraintName("documento_id_prestamo_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(documento => documento.Admin)
            .WithMany()
            .HasForeignKey(documento => documento.IdAdmin)
            .HasConstraintName("documento_id_admin_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(documento => documento.IdMovimiento)
            .HasDatabaseName("ix_documento_movimiento");

        builder.HasIndex(documento => documento.IdPrestamo)
            .HasDatabaseName("ix_documento_prestamo");
    }
}

/// <summary>Mapeo de RESPALDO.</summary>
public sealed class RespaldoConfiguracion : IEntityTypeConfiguration<Respaldo>
{
    public void Configure(EntityTypeBuilder<Respaldo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("respaldo", tabla =>
            tabla.HasCheckConstraint("respaldo_tamano_bytes_check", "tamano_bytes >= 0"));

        builder.HasKey(respaldo => respaldo.Id).HasName("respaldo_pkey");

        builder.Property(respaldo => respaldo.Id)
            .HasColumnName("id_respaldo")
            .ValueGeneratedOnAdd();

        builder.Property(respaldo => respaldo.Numero)
            .HasColumnName("numero")
            .IsRequired();

        builder.Property(respaldo => respaldo.NombreArchivo)
            .HasColumnName("nombre_archivo")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(respaldo => respaldo.Ruta)
            .HasColumnName("ruta")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(respaldo => respaldo.FechaHora)
            .HasColumnName("fecha_hora")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(respaldo => respaldo.TamanoBytes)
            .HasColumnName("tamano_bytes")
            .HasDefaultValue(0L)
            .IsRequired();

        builder.Property(respaldo => respaldo.IdAdmin)
            .HasColumnName("id_admin");

        builder.Property(respaldo => respaldo.Verificado)
            .HasColumnName("verificado")
            .HasDefaultValue(false)
            .IsRequired();

        builder.HasOne(respaldo => respaldo.Admin)
            .WithMany()
            .HasForeignKey(respaldo => respaldo.IdAdmin)
            .HasConstraintName("respaldo_id_admin_fkey")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasAlternateKey(respaldo => respaldo.Numero)
            .HasName("uq_respaldo_numero");

        builder.HasAlternateKey(respaldo => respaldo.NombreArchivo)
            .HasName("uq_respaldo_nombre");
    }
}

/// <summary>Mapeo de IMPORTACION.</summary>
public sealed class ImportacionConfiguracion : IEntityTypeConfiguration<Importacion>
{
    public void Configure(EntityTypeBuilder<Importacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("importacion", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_importacion_estado",
                "estado IN ('COMPLETADA', 'CON_ERRORES', 'FALLIDA')");
            tabla.HasCheckConstraint("importacion_filas_totales_check", "filas_totales >= 0");
            tabla.HasCheckConstraint("importacion_filas_ok_check", "filas_ok >= 0");
            tabla.HasCheckConstraint("importacion_filas_error_check", "filas_error >= 0");
        });

        builder.HasKey(importacion => importacion.Id).HasName("importacion_pkey");

        builder.Property(importacion => importacion.Id)
            .HasColumnName("id_importacion")
            .ValueGeneratedOnAdd();

        builder.Property(importacion => importacion.NombreArchivo)
            .HasColumnName("nombre_archivo")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(importacion => importacion.FechaHora)
            .HasColumnName("fecha_hora")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(importacion => importacion.IdAdmin)
            .HasColumnName("id_admin");

        builder.Property(importacion => importacion.FilasTotales)
            .HasColumnName("filas_totales")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(importacion => importacion.FilasOk)
            .HasColumnName("filas_ok")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(importacion => importacion.FilasError)
            .HasColumnName("filas_error")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(importacion => importacion.DetalleErrores)
            .HasColumnName("detalle_errores")
            .HasColumnType("jsonb");

        builder.Property(importacion => importacion.Estado)
            .HasColumnName("estado")
            .HasConversion(Conversores.CodigoDb<EstadoImportacion>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'COMPLETADA'")
            .IsRequired();

        builder.HasOne(importacion => importacion.Admin)
            .WithMany()
            .HasForeignKey(importacion => importacion.IdAdmin)
            .HasConstraintName("importacion_id_admin_fkey")
            .OnDelete(DeleteBehavior.SetNull);
    }
}
