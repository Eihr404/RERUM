using System.IO.Compression;
using ClosedXML.Excel;
using Rerum.Application.Configuration;
using Rerum.Application.Importaciones;
using Rerum.Infrastructure.Importaciones;

namespace Rerum.IntegrationTests;

public sealed class LectorInventarioExcelTests
{
    [Fact]
    public void LeeLasCincoFilasDelLibroSinteticoConElFormatoInstitucional()
    {
        using var libro = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Inventario_F2_Sintetico.xlsx"));
        var filas = new LectorInventarioExcel().Leer(libro, new ImportacionOptions().Hoja, ImportacionService.FilaInicial);
        Assert.Equal(5, filas.Count);
        Assert.Equal("F2-ADM-0011", filas[0].Codigo);
        Assert.Null(filas[1].Descripcion);
        Assert.Equal(filas[0].Codigo, filas[2].Codigo);
        Assert.Equal("F2-SEG-0013", filas[3].Codigo);
        Assert.Equal("F2-ADM-0014", filas[4].Codigo);
    }

    [Fact]
    public void PlantillaAceptaLaPrimeraFilaDeDatosYOmiteLaHojaDeInstrucciones()
    {
        string nombre = new ImportacionOptions().Hoja;
        using var plantilla = new MemoryStream(PlantillaInventarioExcel.Generar(nombre));
        var lector = new LectorInventarioExcel();
        Assert.Empty(lector.Leer(plantilla, nombre, ImportacionService.FilaInicial));

        plantilla.Position = 0;
        using var libro = new XLWorkbook(plantilla);
        var hoja = libro.Worksheet(nombre);
        int fila = ImportacionService.FilaInicial;
        hoja.Cell(fila, 1).Value = 1;
        hoja.Cell(fila, 2).Value = 1;
        hoja.Cell(fila, 3).Value = "Silla sintética";
        hoja.Cell(fila, 4).Value = "Área sintética";
        hoja.Cell(fila, 5).Value = "EJ-ADM";
        hoja.Cell(fila, 6).Value = "EJ-ADM-0001";
        using var completado = new MemoryStream();
        libro.SaveAs(completado);
        completado.Position = 0;

        var leida = Assert.Single(lector.Leer(completado, nombre, fila));
        Assert.Equal(fila, leida.Fila);
        Assert.Equal("EJ-ADM-0001", leida.Codigo);
        Assert.Equal("1", leida.Cantidad);
    }

    [Fact]
    public void RechazaUnArchivoQueNoEsUnLibroExcel()
    {
        using var archivo = new MemoryStream([0, 1, 2, 3]);
        var lector = new LectorInventarioExcel();

        Assert.Throws<InvalidDataException>(() => lector.Leer(archivo, "Inventario", 1));
    }

    [Fact]
    public void RechazaUnArchivoConDemasiadasPartesAntesDeAbrirElLibro()
    {
        using var archivo = new MemoryStream();
        using (var paquete = new ZipArchive(archivo, ZipArchiveMode.Create, leaveOpen: true))
        {
            for (int indice = 0; indice < 513; indice++)
            {
                paquete.CreateEntry(FormattableString.Invariant($"parte-{indice}.xml"));
            }
        }

        archivo.Position = 0;
        var lector = new LectorInventarioExcel();

        var error = Assert.Throws<InvalidDataException>(() => lector.Leer(archivo, "Inventario", 1));
        Assert.Contains("partes", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
