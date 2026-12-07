using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Configurations;

/// <summary>Mapeo de ADMINISTRACION.</summary>
public sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("administracion", tabla =>
        {
            tabla.HasCheckConstraint("ck_administracion_rol", "rol_db IN ('r_admin', 'r_asistente')");
            tabla.HasCheckConstraint("ck_administracion_presidente", "NOT es_presidente OR rol_db = 'r_admin'");
            tabla.HasCheckConstraint("ck_administracion_presidente_lectura", "NOT (es_presidente AND solo_lectura)");
            tabla.HasCheckConstraint("administracion_intentos_fallidos_check", "intentos_fallidos >= 0");
        });

        builder.HasKey(usuario => usuario.Id).HasName("administracion_pkey");

        builder.Property(usuario => usuario.Id)
            .HasColumnName("id_admin")
            .ValueGeneratedOnAdd();

        builder.Property(usuario => usuario.Cedula)
            .HasColumnName("cedula")
            .HasMaxLength(13)
            .IsRequired();

        builder.Property(usuario => usuario.Nombres)
            .HasColumnName("nombres_admin")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(usuario => usuario.Telefono)
            .HasColumnName("telefono_admin")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(usuario => usuario.Cargo)
            .HasColumnName("cargo")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(usuario => usuario.Rol)
            .HasColumnName("rol_db")
            .HasConversion(Conversores.CodigoDb<RolUsuario>())
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(usuario => usuario.Username)
            .HasColumnName("username")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(usuario => usuario.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(usuario => usuario.Activo)
            .HasColumnName("estado_admin")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(usuario => usuario.UltimoAcceso)
            .HasColumnName("ultimo_acceso");

        builder.Property(usuario => usuario.DebeCambiarPassword)
            .HasColumnName("debe_cambiar_password")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(usuario => usuario.IntentosFallidos)
            .HasColumnName("intentos_fallidos")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(usuario => usuario.BloqueadoHasta)
            .HasColumnName("bloqueado_hasta");

        builder.Property(usuario => usuario.EsPresidente)
            .HasColumnName("es_presidente")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(usuario => usuario.SoloLectura)
            .HasColumnName("solo_lectura")
            .HasDefaultValue(false)
            .IsRequired();

        builder.HasAlternateKey(usuario => usuario.Cedula)
            .HasName("uq_administracion_cedula");

        builder.HasAlternateKey(usuario => usuario.Username)
            .HasName("uq_administracion_username");

        builder.HasIndex(usuario => usuario.EsPresidente)
            .IsUnique()
            .HasFilter("es_presidente = TRUE")
            .HasDatabaseName("ux_administracion_presidente");

        builder.HasMany(usuario => usuario.Sesiones)
            .WithOne(sesion => sesion.Usuario)
            .HasForeignKey(sesion => sesion.IdUsuario)
            .HasConstraintName("sesion_usuario_id_admin_fkey")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Mapeo de SESION_USUARIO.</summary>
public sealed class SesionUsuarioConfiguracion : IEntityTypeConfiguration<SesionUsuario>
{
    public void Configure(EntityTypeBuilder<SesionUsuario> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("sesion_usuario", tabla =>
            tabla.HasCheckConstraint("ck_sesion_usuario_estado", "estado IN ('ACTIVA', 'CERRADA', 'REVOCADA')"));

        builder.HasKey(sesion => sesion.Id).HasName("sesion_usuario_pkey");

        builder.Property(sesion => sesion.Id)
            .HasColumnName("id_sesion")
            .HasDefaultValueSql("gen_random_uuid()")
            .ValueGeneratedOnAdd();

        builder.Property(sesion => sesion.IdUsuario)
            .HasColumnName("id_admin")
            .IsRequired();

        builder.Property(sesion => sesion.TokenHash)
            .HasColumnName("token_hash")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(sesion => sesion.Equipo)
            .HasColumnName("equipo")
            .HasMaxLength(100);

        builder.Property(sesion => sesion.DireccionIp)
            .HasColumnName("direccion_ip")
            .HasMaxLength(45);

        builder.Property(sesion => sesion.FechaInicio)
            .HasColumnName("fecha_inicio")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(sesion => sesion.UltimaActividad)
            .HasColumnName("ultima_actividad")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(sesion => sesion.FechaFin)
            .HasColumnName("fecha_fin");

        builder.Property(sesion => sesion.Estado)
            .HasColumnName("estado")
            .HasConversion(Conversores.CodigoDb<EstadoSesion>())
            .HasMaxLength(20)
            .HasDefaultValueSql("'ACTIVA'")
            .IsRequired();

        builder.HasAlternateKey(sesion => sesion.TokenHash)
            .HasName("uq_sesion_usuario_token");

        builder.HasIndex(sesion => sesion.IdUsuario, "ix_sesion_usuario_admin");

        builder.HasIndex(sesion => sesion.IdUsuario, "ux_sesion_usuario_activa")
            .IsUnique()
            .HasFilter("estado = 'ACTIVA'");
    }
}

/// <summary>Mapeo de AUDITORIA.</summary>
public sealed class AuditoriaConfiguracion : IEntityTypeConfiguration<Auditoria>
{
    public void Configure(EntityTypeBuilder<Auditoria> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("auditoria");

        builder.HasKey(auditoria => auditoria.Id).HasName("auditoria_pkey");

        builder.Property(auditoria => auditoria.Id)
            .HasColumnName("id_auditoria")
            .ValueGeneratedOnAdd();

        builder.Property(auditoria => auditoria.IdUsuario)
            .HasColumnName("id_admin");

        builder.Property(auditoria => auditoria.Accion)
            .HasColumnName("accion")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(auditoria => auditoria.Entidad)
            .HasColumnName("entidad")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(auditoria => auditoria.IdEntidad)
            .HasColumnName("id_entidad")
            .HasMaxLength(100);

        builder.Property(auditoria => auditoria.DatosAntes)
            .HasColumnName("datos_antes")
            .HasColumnType("jsonb");

        builder.Property(auditoria => auditoria.DatosDespues)
            .HasColumnName("datos_despues")
            .HasColumnType("jsonb");

        builder.Property(auditoria => auditoria.FechaHora)
            .HasColumnName("fecha_hora")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(auditoria => auditoria.DireccionIp)
            .HasColumnName("direccion_ip")
            .HasMaxLength(45);

        builder.Property(auditoria => auditoria.Equipo)
            .HasColumnName("equipo")
            .HasMaxLength(100);

        builder.HasOne(auditoria => auditoria.Usuario)
            .WithMany()
            .HasForeignKey(auditoria => auditoria.IdUsuario)
            .HasConstraintName("auditoria_id_admin_fkey")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(auditoria => auditoria.FechaHora)
            .HasDatabaseName("ix_auditoria_fecha");

        builder.HasIndex(auditoria => auditoria.IdUsuario)
            .HasDatabaseName("ix_auditoria_admin");

        builder.HasIndex(auditoria => auditoria.Entidad)
            .HasDatabaseName("ix_auditoria_entidad");
    }
}

/// <summary>Mapeo de CONFIGURACION.</summary>
public sealed class ConfiguracionConfiguracion : IEntityTypeConfiguration<Configuracion>
{
    public void Configure(EntityTypeBuilder<Configuracion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("configuracion");

        builder.HasKey(configuracion => configuracion.Clave).HasName("configuracion_pkey");

        builder.Property(configuracion => configuracion.Clave)
            .HasColumnName("clave")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.Property(configuracion => configuracion.Valor)
            .HasColumnName("valor")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(configuracion => configuracion.Descripcion)
            .HasColumnName("descripcion")
            .HasMaxLength(300);

        builder.Property(configuracion => configuracion.IdUsuarioModifica)
            .HasColumnName("id_admin_modifica");

        builder.Property(configuracion => configuracion.FechaHora)
            .HasColumnName("fecha_hora")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(configuracion => configuracion.UsuarioModifica)
            .WithMany()
            .HasForeignKey(configuracion => configuracion.IdUsuarioModifica)
            .HasConstraintName("configuracion_id_admin_modifica_fkey")
            .OnDelete(DeleteBehavior.SetNull);
    }
}
