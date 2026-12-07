using System.IO.Compression;
using Rerum.Infrastructure.Importaciones;

namespace Rerum.IntegrationTests;

public sealed class LectorInventarioExcelTests
{
    [Fact]
    public void RechazaUnArchivoQueNoEsUnLibroExcel()
    {
        using var archivo = new MemoryStream([0, 1, 2, 3]);
        var lector = new LectorInventarioExcel();

        var error = Assert.Throws<ArgumentException>(() => lector.Leer(archivo, "Inventario", 1));

        Assert.IsType<InvalidDataException>(error.InnerException);
    }

    [Fact]
    public void RechazaUnArchivoConDemasiadasPartesAntesDeAbrirElLibro()
    {
        using var archivo = new MemoryStream();
        using (var paquete = new ZipArchive(archivo, ZipArchiveMode.Create, leaveOpen: true))
        {
            for (int indice = 0; indice < 257; indice++)
            {
                paquete.CreateEntry(FormattableString.Invariant($"parte-{indice}.xml"));
            }
        }

        archivo.Position = 0;
        var lector = new LectorInventarioExcel();

        var error = Assert.Throws<ArgumentException>(() => lector.Leer(archivo, "Inventario", 1));

        Assert.IsType<InvalidDataException>(error.InnerException);
    }
}
