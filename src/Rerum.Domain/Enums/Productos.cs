using System.ComponentModel;

namespace Rerum.Domain.Enums;

/// <summary>Tipo de producto. En la base, TRUE es consumible y FALSE es activo.</summary>
public enum TipoProducto
{
    Consumible,
    Activo
}

/// <summary>Estado general de un producto.</summary>
public enum EstadoProducto
{
    [Description("DISPONIBLE")]
    Disponible,

    [Description("PRESTADO")]
    Prestado,

    [Description("BAJA")]
    Baja,

    [Description("MANTENIMIENTO")]
    Mantenimiento
}

/// <summary>Estado físico u operativo del producto.</summary>
public enum EstadoOperativoProducto
{
    [Description("BUENO")]
    Bueno,

    [Description("REGULAR")]
    Regular,

    [Description("MALO")]
    Malo,

    [Description("FUERA_DE_SERVICIO")]
    FueraDeServicio
}
