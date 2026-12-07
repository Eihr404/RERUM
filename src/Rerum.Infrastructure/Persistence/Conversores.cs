using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Rerum.Domain.Comun;
using Rerum.Domain.Enums;
using Rerum.Domain.ValueObjects;

namespace Rerum.Infrastructure.Persistence;

/// <summary>Conversores compartidos entre las configuraciones de entidades.</summary>
internal static class Conversores
{
    /// <summary>Guarda un enum como el código de texto que usa la base.</summary>
    public static ValueConverter<TEnum, string> CodigoDb<TEnum>()
        where TEnum : struct, Enum
        => new(valor => valor.ACodigo(), codigo => EnumDb.DesdeCodigo<TEnum>(codigo));

    /// <summary>En la base, TRUE es consumible y FALSE es activo.</summary>
    public static ValueConverter<TipoProducto, bool> TipoProductoBooleano()
        => new(
            valor => valor == TipoProducto.Consumible,
            consumible => consumible ? TipoProducto.Consumible : TipoProducto.Activo);

    /// <summary>Guarda solo la ruta relativa del documento.</summary>
    public static ValueConverter<RutaDocumento, string> RutaRelativa()
        => new(valor => valor.Valor, ruta => RutaDocumento.Crear(ruta));
}

/// <summary>Normaliza las fechas a UTC para que PostgreSQL use TIMESTAMPTZ.</summary>
public sealed class ConversorFechaHora : ValueConverter<DateTimeOffset, DateTime>
{
    public ConversorFechaHora()
        : base(
            valor => valor.UtcDateTime,
            valor => new DateTimeOffset(DateTime.SpecifyKind(valor, DateTimeKind.Utc)))
    {
    }
}

/// <summary>Normaliza las fechas opcionales a UTC para que PostgreSQL use TIMESTAMPTZ.</summary>
public sealed class ConversorFechaHoraOpcional : ValueConverter<DateTimeOffset?, DateTime?>
{
    public ConversorFechaHoraOpcional()
        : base(
            valor => valor.HasValue ? valor.Value.UtcDateTime : null,
            valor => valor.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(valor.Value, DateTimeKind.Utc))
                : null)
    {
    }
}
