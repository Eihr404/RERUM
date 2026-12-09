using ClosedXML.Excel;

namespace Rerum.Infrastructure.Importaciones;

public static class PlantillaInventarioExcel
{
    public static byte[] Generar(string hojaDatos)
    {
        using var libro = new XLWorkbook();
        var datos = libro.AddWorksheet(hojaDatos);
        datos.Cell("A1").Value = "RERUM • Inventario de activos individuales";
        datos.Cell("A2").Value = "Complete una fila por activo desde la fila 4. Consulte la hoja de instrucciones.";
        string[] campos = ["Consecutivo", "Cantidad", "Descripción", "Área", "Prefijo", "Código"];
        for (int indice = 0; indice < campos.Length; indice++)
        {
            datos.Cell(3, indice + 1).Value = campos[indice];
        }

        datos.Range("A3:F3").Style.Font.Bold = true;
        datos.Range("A3:F3").Style.Fill.BackgroundColor = XLColor.AliceBlue;
        datos.Columns(1, 6).Width = 18;
        datos.Column(3).Width = 42;
        datos.Column(4).Width = 28;
        datos.Columns(5, 6).Style.NumberFormat.Format = "@";
        datos.SheetView.FreezeRows(3);

        var instrucciones = libro.AddWorksheet(hojaDatos == "Instrucciones" ? "Cómo completar" : "Instrucciones");
        instrucciones.Column(1).Width = 95;
        instrucciones.Cell("A1").Value = "Cómo completar la plantilla";
        instrucciones.Cell("A1").Style.Font.Bold = true;
        instrucciones.Cell("A2").Value = "Use cantidad 1 y una fila por activo con su código original. Conserve los ceros.";
        instrucciones.Cell("A3").Value = "El área y el prefijo deben corresponder al inventario. Revise los errores antes de confirmar.";
        instrucciones.Cell("A4").Value = "Ejemplo sintético: 1 | 1 | Silla de prueba | Área de prueba | EJ-ADM | EJ-ADM-0001";
        instrucciones.Cell("A5").Value = "Los ejemplos de esta hoja quedan fuera de la importación.";
        using var contenido = new MemoryStream();
        libro.SaveAs(contenido);
        return contenido.ToArray();
    }
}
