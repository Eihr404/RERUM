using System.ComponentModel;

namespace Rerum.Domain.Enums;

/// <summary>Valores del catálogo ESTADO_PRESTAMO.</summary>
public enum EstadoPrestamoCodigo
{
    [Description("PENDIENTE")]
    Pendiente,

    [Description("FINALIZADO")]
    Finalizado,

    [Description("ATRASADO")]
    Atrasado
}

/// <summary>Estado de una compra.</summary>
public enum EstadoCompra
{
    [Description("PENDIENTE")]
    Pendiente,

    [Description("APROBADA")]
    Aprobada,

    [Description("RECHAZADA")]
    Rechazada,

    [Description("ANULADA")]
    Anulada
}

/// <summary>Resultado de una importación de Excel.</summary>
public enum EstadoImportacion
{
    [Description("COMPLETADA")]
    Completada,

    [Description("CON_ERRORES")]
    ConErrores,

    [Description("FALLIDA")]
    Fallida
}
