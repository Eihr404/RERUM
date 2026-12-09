using System.Globalization;
using System.Text.RegularExpressions;
using Rerum.Domain.Comun;

namespace Rerum.Domain.ValueObjects;

/// <summary>
/// Nombre del archivo de respaldo. La fecha y la hora van al final para
/// poder ordenar los respaldos. En Windows se usa guion en lugar de dos
/// puntos porque ":" no es válido en un nombre de archivo.
/// </summary>
public sealed partial record NombreRespaldo
{
    private NombreRespaldo(string valor)
    {
        Valor = valor;
    }

    public string Valor { get; }

    /// <summary>Genera un nombre como respaldo001-04-12-2026-22-15.dump.</summary>
    public static NombreRespaldo Crear(int numero, DateTimeOffset fecha, bool integral = false)
    {
        if (numero <= 0)
        {
            throw new ReglaNegocioException("El número de respaldo debe ser mayor que cero.");
        }

        string valor = string.Format(
            CultureInfo.InvariantCulture,
            "respaldo{0:D3}-{1:dd-MM-yyyy-HH-mm}.dump",
            numero,
            fecha);

        return new NombreRespaldo(integral ? Path.ChangeExtension(valor, ".zip") : valor);
    }

    /// <summary>Valida un nombre de respaldo existente.</summary>
    public static NombreRespaldo Desde(string valor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valor);

        string recortado = valor.Trim();

        if (!Patron().IsMatch(recortado))
        {
            throw new ReglaNegocioException(
                "El nombre del respaldo debe tener el formato respaldoNNN-DD-MM-YYYY-HH-MM con extensión .dump o .zip.");
        }

        return new NombreRespaldo(recortado);
    }

    [GeneratedRegex(@"^respaldo\d{3,}-\d{2}-\d{2}-\d{4}-\d{2}-\d{2}\.(dump|zip)\z", RegexOptions.CultureInvariant)]
    private static partial Regex Patron();

    public override string ToString() => Valor;
}
