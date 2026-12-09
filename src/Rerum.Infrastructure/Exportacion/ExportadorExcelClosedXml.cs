using ClosedXML.Excel;
using Rerum.Application.Exportacion;

namespace Rerum.Infrastructure.Exportacion;

/// <summary>Exportación XLSX compartida con textos escritos como valores, nunca fórmulas.</summary>
public sealed class ExportadorExcelClosedXml : IExportadorExcel
{
    public byte[] ExportarTabla(
        string nombreHoja,
        IReadOnlyList<string> encabezados,
        IReadOnlyList<IReadOnlyList<string>> filas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreHoja);
        ArgumentNullException.ThrowIfNull(encabezados);
        ArgumentNullException.ThrowIfNull(filas);
        if (encabezados.Count == 0 || encabezados.Count > 64 || filas.Count > 100_000
            || filas.Any(fila => fila.Count != encabezados.Count))
        {
            throw new ArgumentException("La tabla Excel excede los límites o tiene filas con columnas inconsistentes.");
        }

        using var libro = new XLWorkbook();
        IXLWorksheet hoja = libro.Worksheets.Add(nombreHoja[..Math.Min(nombreHoja.Length, 31)]);
        for (int columna = 0; columna < encabezados.Count; columna++)
        {
            hoja.Cell(1, columna + 1).Value = encabezados[columna];
        }

        for (int indiceFila = 0; indiceFila < filas.Count; indiceFila++)
        {
            IReadOnlyList<string> fila = filas[indiceFila];
            for (int columna = 0; columna < fila.Count; columna++)
            {
                hoja.Cell(indiceFila + 2, columna + 1).Value = fila[columna];
                hoja.Cell(indiceFila + 2, columna + 1).Style.NumberFormat.Format = "@";
            }
        }

        IXLRange rango = hoja.Range(1, 1, filas.Count + 1, encabezados.Count);
        rango.SetAutoFilter();
        hoja.Row(1).Style.Font.Bold = true;
        hoja.SheetView.FreezeRows(1);
        hoja.Columns(1, encabezados.Count).AdjustToContents(1, 60);
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }

    public byte[] ExportarTablaConTipos(string nombreHoja, IReadOnlyList<string> encabezados,
        IReadOnlyList<IReadOnlyList<object?>> filas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreHoja);
        ArgumentNullException.ThrowIfNull(encabezados);
        ArgumentNullException.ThrowIfNull(filas);
        if (encabezados.Count == 0 || encabezados.Count > 64 || filas.Count > 100_000
            || filas.Any(fila => fila.Count != encabezados.Count))
        {
            throw new ArgumentException("La tabla Excel excede los límites o tiene filas con columnas inconsistentes.");
        }

        using var libro = new XLWorkbook();
        IXLWorksheet hoja = libro.Worksheets.Add(nombreHoja[..Math.Min(nombreHoja.Length, 31)]);
        for (int columna = 0; columna < encabezados.Count; columna++)
        {
            hoja.Cell(1, columna + 1).Value = encabezados[columna];
        }

        for (int indiceFila = 0; indiceFila < filas.Count; indiceFila++)
        {
            for (int columna = 0; columna < encabezados.Count; columna++)
            {
                object? valor = filas[indiceFila][columna];
                IXLCell celda = hoja.Cell(indiceFila + 2, columna + 1);
                celda.Value = valor switch
                {
                    null => Blank.Value,
                    DateOnly fecha => fecha.ToDateTime(TimeOnly.MinValue),
                    DateTimeOffset fecha => fecha.UtcDateTime,
                    DateTime fecha => fecha,
                    string texto => texto,
                    int numero => numero,
                    long numero => numero,
                    decimal numero => numero,
                    double numero => numero,
                    bool booleano => booleano,
                    _ => Convert.ToString(valor, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty
                };
            }
        }

        IXLRange rango = hoja.Range(1, 1, filas.Count + 1, encabezados.Count);
        rango.SetAutoFilter();
        hoja.Row(1).Style.Font.Bold = true;
        hoja.SheetView.FreezeRows(1);
        hoja.Columns(1, encabezados.Count).AdjustToContents(1, 60);
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }
}
