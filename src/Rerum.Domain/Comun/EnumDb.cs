using System.ComponentModel;
using System.Reflection;

namespace Rerum.Domain.Comun;

/// <summary>
/// Traduce los enums del dominio a los códigos que se guardan en la base
/// y viceversa. Los códigos se declaran con <see cref="DescriptionAttribute"/>.
/// </summary>
public static class EnumDb
{
    /// <summary>Obtiene el código de base de datos de un valor de enum.</summary>
    public static string ACodigo<TEnum>(this TEnum valor)
        where TEnum : struct, Enum
    {
        FieldInfo? campo = typeof(TEnum).GetField(valor.ToString());
        DescriptionAttribute? atributo = campo?.GetCustomAttribute<DescriptionAttribute>();

        if (atributo is null)
        {
            throw new InvalidOperationException(
                $"El valor {typeof(TEnum).Name}.{valor} no tiene un código de base de datos.");
        }

        return atributo.Description;
    }

    /// <summary>Convierte un código de base de datos al valor de enum correspondiente.</summary>
    public static TEnum DesdeCodigo<TEnum>(string codigo)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(codigo);

        foreach (FieldInfo campo in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            DescriptionAttribute? atributo = campo.GetCustomAttribute<DescriptionAttribute>();

            if (atributo is not null && string.Equals(atributo.Description, codigo, StringComparison.Ordinal))
            {
                return (TEnum)campo.GetValue(null)!;
            }
        }

        throw new ArgumentException(
            $"El código '{codigo}' no es válido para {typeof(TEnum).Name}.",
            nameof(codigo));
    }
}
