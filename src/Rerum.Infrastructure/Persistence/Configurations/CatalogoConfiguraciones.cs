using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de AREA_PROV.</summary>
public sealed class AreaProveedorConfiguracion : IEntityTypeConfiguration<AreaProveedor>
{
    public void Configure(EntityTypeBuilder<AreaProveedor> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("area_prov");
        builder.HasKey(area => area.Id).HasName("area_prov_pkey");

        builder.Property(area => area.Id)
            .HasColumnName("id_area_prov")
            .ValueGeneratedOnAdd();

        builder.Property(area => area.Nombre)
            .HasColumnName("area_prov_nombre")
            .HasMaxLength(60)
            .IsRequired();

        builder.HasAlternateKey(area => area.Nombre)
            .HasName("uq_area_prov_nombre");
    }
}

/// <summary>Mapeo de AREA_TRABAJO.</summary>
public sealed class AreaTrabajoConfiguracion : IEntityTypeConfiguration<AreaTrabajo>
{
    public void Configure(EntityTypeBuilder<AreaTrabajo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("area_trabajo");
        builder.HasKey(area => area.Id).HasName("area_trabajo_pkey");

        builder.Property(area => area.Id)
            .HasColumnName("id_area_trab")
            .ValueGeneratedOnAdd();

        builder.Property(area => area.Nombre)
            .HasColumnName("area_trab_nombre")
            .HasMaxLength(50)
            .IsRequired();

        builder.HasIndex(area => area.Nombre)
            .IsUnique()
            .HasDatabaseName("uq_area_trabajo_nombre");
    }
}

/// <summary>Mapeo de CATEGORIA_AREA.</summary>
public sealed class CategoriaAreaConfiguracion : IEntityTypeConfiguration<CategoriaArea>
{
    public void Configure(EntityTypeBuilder<CategoriaArea> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("categoria_area");
        builder.HasKey(categoria => categoria.Id).HasName("categoria_area_pkey");

        builder.Property(categoria => categoria.Id)
            .HasColumnName("id_categoria")
            .ValueGeneratedOnAdd();

        builder.Property(categoria => categoria.NombreArea)
            .HasColumnName("nombre_area")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(categoria => categoria.CodigoPrefijo)
            .HasColumnName("codigo_prefijo")
            .HasMaxLength(10)
            .IsRequired();

        builder.HasAlternateKey(categoria => new { categoria.NombreArea, categoria.CodigoPrefijo })
            .HasName("uq_categoria_area_nombre_prefijo");

        builder.HasIndex(categoria => categoria.NombreArea)
            .HasDatabaseName("ix_categoria_area_nombre");

        builder.HasIndex(categoria => categoria.CodigoPrefijo)
            .HasDatabaseName("ix_categoria_area_prefijo");
    }
}

/// <summary>Mapeo de ESTADO_PRESTAMO.</summary>
public sealed class EstadoPrestamoConfiguracion : IEntityTypeConfiguration<EstadoPrestamo>
{
    public void Configure(EntityTypeBuilder<EstadoPrestamo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("estado_prestamo");
        builder.HasKey(estado => estado.Id).HasName("estado_prestamo_pkey");

        builder.Property(estado => estado.Id)
            .HasColumnName("id_estado")
            .ValueGeneratedOnAdd();

        builder.Property(estado => estado.Codigo)
            .HasColumnName("es_pres_desc")
            .HasConversion(Conversores.CodigoDb<EstadoPrestamoCodigo>())
            .HasMaxLength(50)
            .IsRequired();

        builder.HasAlternateKey(estado => estado.Codigo)
            .HasName("uq_estado_prestamo_desc");
    }
}

/// <summary>Mapeo de MEDIDA.</summary>
public sealed class MedidaConfiguracion : IEntityTypeConfiguration<Medida>
{
    public void Configure(EntityTypeBuilder<Medida> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("medida");
        builder.HasKey(medida => medida.Id).HasName("medida_pkey");

        builder.Property(medida => medida.Id)
            .HasColumnName("id_unidad")
            .ValueGeneratedOnAdd();

        builder.Property(medida => medida.Nombre)
            .HasColumnName("med_nombre")
            .HasMaxLength(50)
            .IsRequired();

        builder.HasAlternateKey(medida => medida.Nombre)
            .HasName("uq_medida_nombre");
    }
}

/// <summary>Mapeo de TALLA.</summary>
public sealed class TallaConfiguracion : IEntityTypeConfiguration<Talla>
{
    public void Configure(EntityTypeBuilder<Talla> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("talla");
        builder.HasKey(talla => talla.Id).HasName("talla_pkey");

        builder.Property(talla => talla.Id)
            .HasColumnName("id_talla")
            .ValueGeneratedOnAdd();

        builder.Property(talla => talla.Nombre)
            .HasColumnName("talla_nombre")
            .HasMaxLength(40)
            .IsRequired();

        builder.HasAlternateKey(talla => talla.Nombre)
            .HasName("uq_talla_nombre");
    }
}
