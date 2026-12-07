using Rerum.Domain.Comun;
using Rerum.Domain.Enums;

namespace Rerum.Domain.Entidades;

/// <summary>Cuenta de acceso al sistema. Se guarda en la tabla ADMINISTRACION.</summary>
public sealed class Usuario
{
    public int Id { get; set; }

    public string Cedula { get; set; } = string.Empty;

    public string Nombres { get; set; } = string.Empty;

    public string Telefono { get; set; } = string.Empty;

    public string Cargo { get; set; } = string.Empty;

    public RolUsuario Rol { get; set; } = RolUsuario.Asistente;

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;

    public DateTimeOffset? UltimoAcceso { get; set; }

    public bool DebeCambiarPassword { get; set; } = true;

    public int IntentosFallidos { get; set; }

    public DateTimeOffset? BloqueadoHasta { get; set; }

    public bool EsPresidente { get; set; }

    public bool SoloLectura { get; set; }

    public ICollection<SesionUsuario> Sesiones { get; } = new List<SesionUsuario>();

    /// <summary>Una cuenta inactiva o de solo lectura no puede modificar datos.</summary>
    public bool PuedeEscribir => Activo && !SoloLectura;

    /// <summary>Solo la cuenta presidencial activa puede cambiar la hora límite.</summary>
    public bool PuedeCambiarHoraLimitePrestamo => Activo && EsPresidente && !SoloLectura;

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(Cedula))
        {
            throw new ReglaNegocioException("La cédula del usuario es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(Nombres))
        {
            throw new ReglaNegocioException("Los nombres del usuario son obligatorios.");
        }

        if (string.IsNullOrWhiteSpace(Username))
        {
            throw new ReglaNegocioException("El nombre de usuario es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(PasswordHash))
        {
            throw new ReglaNegocioException("El hash de la contraseña es obligatorio.");
        }

        if (IntentosFallidos < 0)
        {
            throw new ReglaNegocioException("Los intentos fallidos no pueden ser negativos.");
        }

        if (EsPresidente && Rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo una cuenta de administrador puede ser presidente.");
        }

        if (EsPresidente && SoloLectura)
        {
            throw new ReglaNegocioException("La cuenta presidencial no puede estar en modo de solo lectura.");
        }
    }

    public void RegistrarAcceso(DateTimeOffset fecha)
    {
        UltimoAcceso = fecha;
        IntentosFallidos = 0;
        BloqueadoHasta = null;
    }
}

/// <summary>Sesión activa o histórica de un usuario.</summary>
public sealed class SesionUsuario
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public int IdUsuario { get; set; }

    public Usuario? Usuario { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public string? Equipo { get; set; }

    public string? DireccionIp { get; set; }

    public DateTimeOffset FechaInicio { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UltimaActividad { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? FechaFin { get; set; }

    public EstadoSesion Estado { get; set; } = EstadoSesion.Activa;

    public bool EstaActiva => Estado == EstadoSesion.Activa && FechaFin is null;

    public void RegistrarActividad(DateTimeOffset fecha)
    {
        UltimaActividad = fecha;
    }

    public void Cerrar(DateTimeOffset fecha, bool revocada = false)
    {
        FechaFin = fecha;
        Estado = revocada ? EstadoSesion.Revocada : EstadoSesion.Cerrada;
    }
}

/// <summary>Registro de una acción sensible.</summary>
public sealed class Auditoria
{
    public long Id { get; set; }

    public int? IdUsuario { get; set; }

    public Usuario? Usuario { get; set; }

    public string Accion { get; set; } = string.Empty;

    public string Entidad { get; set; } = string.Empty;

    public string? IdEntidad { get; set; }

    public string? DatosAntes { get; set; }

    public string? DatosDespues { get; set; }

    public DateTimeOffset FechaHora { get; set; } = DateTimeOffset.UtcNow;

    public string? DireccionIp { get; set; }

    public string? Equipo { get; set; }
}

/// <summary>Parámetro configurable del sistema.</summary>
public sealed class Configuracion
{
    public string Clave { get; set; } = string.Empty;

    public string Valor { get; set; } = string.Empty;

    public string? Descripcion { get; set; }

    public int? IdUsuarioModifica { get; set; }

    public Usuario? UsuarioModifica { get; set; }

    public DateTimeOffset FechaHora { get; set; } = DateTimeOffset.UtcNow;
}
