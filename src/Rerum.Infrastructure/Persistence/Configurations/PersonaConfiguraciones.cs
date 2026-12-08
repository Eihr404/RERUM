using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de TRABAJADORES.</summary>
public sealed class TrabajadorConfiguracion : IEntityTypeConfiguration<Trabajador>
{
    public void Configure(EntityTypeBuilder<Trabajador> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("trabajadores");
        builder.HasKey(trabajador => trabajador.Id).HasName("trabajadores_pkey");

        builder.Property(trabajador => trabajador.Id)
            .HasColumnName("id_trabajador")
            .ValueGeneratedOnAdd();

        builder.Property(trabajador => trabajador.IdAreaTrabajo)
            .HasColumnName("id_area_trab")
            .IsRequired();

        builder.Property(trabajador => trabajador.Identificacion)
            .HasColumnName("identificacion")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(trabajador => trabajador.Nombres)
            .HasColumnName("trab_nombres")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(trabajador => trabajador.Contacto)
            .HasColumnName("contacto")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(trabajador => trabajador.Activo)
            .HasColumnName("trab_estado")
            .HasDefaultValue(true)
            .IsRequired();

        builder.HasOne(trabajador => trabajador.AreaTrabajo)
            .WithMany(area => area.Trabajadores)
            .HasForeignKey(trabajador => trabajador.IdAreaTrabajo)
            .HasConstraintName("trabajadores_id_area_trab_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(trabajador => trabajador.Identificacion)
            .IsUnique()
            .HasDatabaseName("uq_trabajadores_identificacion");

        builder.HasIndex(trabajador => trabajador.IdAreaTrabajo)
            .HasDatabaseName("ix_trabajadores_area");
    }
}

/// <summary>Mapeo de PROVEEDOR.</summary>
public sealed class ProveedorConfiguracion : IEntityTypeConfiguration<Proveedor>
{
    public void Configure(EntityTypeBuilder<Proveedor> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("proveedor", tabla =>
            tabla.HasCheckConstraint("proveedor_lead_time_dias_check", "lead_time_dias IS NULL OR lead_time_dias >= 0"));

        builder.HasKey(proveedor => proveedor.Id).HasName("proveedor_pkey");

        builder.Property(proveedor => proveedor.Id)
            .HasColumnName("id_proveedor")
            .ValueGeneratedOnAdd();

        builder.Property(proveedor => proveedor.IdAreaProveedor)
            .HasColumnName("id_area_prov")
            .IsRequired();

        builder.Property(proveedor => proveedor.Codigo)
            .HasColumnName("codigo_proveedor")
            .HasMaxLength(13)
            .IsRequired();

        builder.Property(proveedor => proveedor.Nombre)
            .HasColumnName("prov_nombre")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(proveedor => proveedor.Telefono)
            .HasColumnName("prov_telefono")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(proveedor => proveedor.CorreoContacto)
            .HasColumnName("correo_contacto")
            .HasMaxLength(100);

        builder.Property(proveedor => proveedor.Descripcion)
            .HasColumnName("descripcion")
            .HasColumnType("text");

        builder.Property(proveedor => proveedor.LeadTimeDias)
            .HasColumnName("lead_time_dias");

        builder.HasOne(proveedor => proveedor.AreaProveedor)
            .WithMany(area => area.Proveedores)
            .HasForeignKey(proveedor => proveedor.IdAreaProveedor)
            .HasConstraintName("proveedor_id_area_prov_fkey")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasAlternateKey(proveedor => proveedor.Codigo)
            .HasName("uq_proveedor_codigo");

        builder.HasIndex(proveedor => proveedor.IdAreaProveedor)
            .HasDatabaseName("ix_proveedor_area");
    }
}
