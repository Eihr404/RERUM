using System.Globalization;
using System.IO.Compression;
using System.Xml;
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
            using var limitado = ValidarPaquete(archivo);
            libro = new XLWorkbook(limitado);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidDataException("El archivo no es un libro de Excel .xlsx válido.", ex);
        }

        using (libro)
        {
            if (!libro.TryGetWorksheet(hoja, out IXLWorksheet? hojaExcel) || hojaExcel is null)
            {
                throw new ArgumentException($"El archivo no contiene la hoja '{hoja}'.", nameof(hoja));
            }

            int ultimaFila = hojaExcel.LastRowUsed()?.RowNumber() ?? 0;
            if (ultimaFila >= filaInicial + 5000)
            {
                throw new ArgumentException("La hoja supera el límite de filas.", nameof(archivo));
            }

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

    private static MemoryStream ValidarPaquete(Stream archivo)
    {
        const int maximoComprimido = 10 * 1024 * 1024;
        const int maximoExpandido = 48 * 1024 * 1024;
        byte[] buffer = new byte[16 * 1024];
        var copia = new MemoryStream();
        try
        {
            int bytes;
            while ((bytes = archivo.Read(buffer)) != 0)
            {
                if (copia.Length + bytes > maximoComprimido)
                {
                    throw new InvalidDataException("El archivo supera el tamaño admitido.");
                }

                copia.Write(buffer, 0, bytes);
            }

            copia.Position = 0;
            using (var paquete = new ZipArchive(copia, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (paquete.Entries.Count > 512)
                {
                    throw new InvalidDataException("El libro contiene demasiadas partes.");
                }

                long expandido = 0;
                int hojas = 0;
                int celdas = 0;
                foreach (ZipArchiveEntry entrada in paquete.Entries)
                {
                    if (entrada.Length > maximoExpandido - expandido)
                    {
                        throw new InvalidDataException("El libro expandido supera el límite.");
                    }

                    using var contenido = entrada.Open();
                    using var parte = new MemoryStream();
                    while ((bytes = contenido.Read(buffer)) != 0)
                    {
                        if ((expandido += bytes) > maximoExpandido)
                        {
                            throw new InvalidDataException("El libro expandido supera el límite.");
                        }

                        parte.Write(buffer, 0, bytes);
                    }

                    if (entrada.FullName.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase)
                        && entrada.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    {
                        if (++hojas > 12)
                        {
                            throw new InvalidDataException("El libro contiene demasiadas hojas.");
                        }

                        parte.Position = 0;
                        using var xml = XmlReader.Create(parte, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
                        while (xml.Read())
                        {
                            if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "c" && ++celdas > 100_000)
                            {
                                throw new InvalidDataException("El libro contiene demasiadas celdas.");
                            }
                        }
                    }
                }
            }

            copia.Position = 0;
            return copia;
        }
        catch
        {
            copia.Dispose();
            throw;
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
