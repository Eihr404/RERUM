using System.ComponentModel;

namespace Rerum.Domain.Enums;

/// <summary>Estado de una operación que requiere aprobación.</summary>
public enum EstadoAprobacion
{
    [Description("PENDIENTE")]
    Pendiente,

    [Description("APROBADA")]
    Aprobada,

    [Description("RECHAZADA")]
    Rechazada
}

/// <summary>Tipo de movimiento de stock.</summary>
public enum TipoMovimiento
{
    [Description("SALIDA")]
    Salida,

    [Description("REPOSICION")]
    Reposicion
}

/// <summary>Tipo de baja de un producto.</summary>
public enum TipoBaja
{
    [Description("FISICA")]
    Fisica,

    [Description("LOGICA")]
    Logica
}

/// <summary>Estado de un documento guardado por ruta.</summary>
public enum EstadoArchivo
{
    [Description("DISPONIBLE")]
    Disponible,

    [Description("NO_ENCONTRADO")]
    NoEncontrado
}
