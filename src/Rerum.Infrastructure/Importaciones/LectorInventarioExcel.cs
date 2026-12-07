using System.Globalization;
using ClosedXML.Excel;
using Rerum.Application.Importaciones;

namespace Rerum.Infrastructure.Importaciones;

public sealed class LectorInventarioExcel : ILectorInventarioExcel
{
    public IReadOnlyList<FilaInventarioExcel> Leer(Stream archivo, string hoja, int filaInicial)
    {
        ArgumentNullException.ThrowIfNull(archivo);
        ArgumentException.ThrowIfNullOrWhiteSpace(hoja);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(filaInicial);

        XLWorkbook libro;
        try
        {
            libro = new XLWorkbook(archivo);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ArgumentException("El archivo no es un libro de Excel .xlsx válido.", nameof(archivo), ex);
        }

        using (libro)
        {
            if (!libro.TryGetWorksheet(hoja, out IXLWorksheet? hojaExcel) || hojaExcel is null)
            {
                throw new ArgumentException($"El archivo no contiene la hoja '{hoja}'.", nameof(hoja));
            }

            int ultimaFila = hojaExcel.LastRowUsed()?.RowNumber() ?? 0;
            List<FilaInventarioExcel> filas = [];

            for (int numero = filaInicial; numero <= ultimaFila; numero++)
            {
                IXLRow fila = hojaExcel.Row(numero);
                string? descripcion = Texto(fila.Cell(3));
                string? area = Texto(fila.Cell(4));
                string? prefijo = Texto(fila.Cell(5));
                string? codigo = Texto(fila.Cell(6));

                if (descripcion is null && area is null && prefijo is null && codigo is null)
                {
                    continue;
                }

                filas.Add(new FilaInventarioExcel(
                    numero,
                    Texto(fila.Cell(1)),
                    Texto(fila.Cell(2)),
                    descripcion,
                    area,
                    prefijo,
                    codigo));
            }

            return filas;
        }
    }

    private static string? Texto(IXLCell celda)
    {
        if (celda.IsEmpty())
        {
            return null;
        }

        XLCellValue valor = celda.HasFormula ? celda.CachedValue : celda.Value;
        string? texto = valor.Type switch
        {
            XLDataType.Blank => null,
            XLDataType.Text => valor.GetText(),
            XLDataType.Number => valor.GetNumber().ToString(CultureInfo.InvariantCulture),
            XLDataType.Boolean => valor.GetBoolean() ? "TRUE" : "FALSE",
            XLDataType.DateTime => valor.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => null
        };

        string? limpio = texto?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio;
    }
}
