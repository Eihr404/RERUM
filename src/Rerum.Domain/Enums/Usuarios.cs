using System.ComponentModel;

namespace Rerum.Domain.Enums;

/// <summary>Roles de base de datos permitidos. No existen roles adicionales.</summary>
public enum RolUsuario
{
    [Description("r_admin")]
    Admin,

    [Description("r_asistente")]
    Asistente
}

/// <summary>Estado de una sesión de usuario.</summary>
public enum EstadoSesion
{
    [Description("ACTIVA")]
    Activa,

    [Description("CERRADA")]
    Cerrada,

    [Description("REVOCADA")]
    Revocada
}
