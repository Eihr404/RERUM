using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Infrastructure.Archivos;

namespace Rerum.IntegrationTests;

public sealed class AlmacenDocumentalTests
{
    [Fact]
    public async Task NombresIgualesNoSeSobrescribenYRepetirLaMismaCargaNoCreaOtroArchivo()
    {
        var (raiz, almacen) = Crear();
        try
        {
            Guid id = Guid.NewGuid();
            var bytes = "%PDF-1.7 sintético"u8.ToArray();
            var primero = await almacen.PrepararAsync(new("acta.pdf", bytes, id), CancellationToken.None);
            var segundo = await almacen.PrepararAsync(new("acta.pdf", bytes), CancellationToken.None);
            Assert.NotEqual(primero.Ruta, segundo.Ruta);
            await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
                almacen.PrepararAsync(new("acta.pdf", bytes, id), CancellationToken.None));
            Assert.Equal(bytes, (await almacen.LeerAsync(primero.Nombre, primero.Ruta, CancellationToken.None)).Contenido);
            Assert.Empty(Directory.GetFiles(raiz, "*.part", SearchOption.AllDirectories));
            almacen.Descartar(primero);
            Assert.Single(Directory.GetFiles(raiz, "*.bin", SearchOption.AllDirectories));
        }
        finally
        {
            Directory.Delete(raiz, recursive: true);
        }
    }

    [Theory]
    [InlineData("../acta.pdf", "%PDF-1.7")]
    [InlineData("acta.pdf:flujo", "%PDF-1.7")]
    [InlineData("acta.exe", "%PDF-1.7")]
    [InlineData("acta.pdf", "formato inválido")]
    public async Task RechazaNombreOContenidoInseguro(string nombre, string texto)
    {
        var (raiz, almacen) = Crear();
        try
        {
            await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() => almacen.PrepararAsync(
                new(nombre, System.Text.Encoding.UTF8.GetBytes(texto)), CancellationToken.None));
            Assert.Empty(Directory.GetFileSystemEntries(raiz));
        }
        finally
        {
            Directory.Delete(raiz, recursive: true);
        }
    }

    [Fact]
    public async Task LimitaTamanosYLimpiaEscrituraCancelada()
    {
        var (raiz, almacen) = Crear();
        try
        {
            byte[] grande = new byte[65];
            "%PDF-"u8.CopyTo(grande);
            await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() => almacen.PrepararAsync(new("acta.pdf", grande), CancellationToken.None));
            using var cancelar = new CancellationTokenSource();
            await cancelar.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                almacen.PrepararAsync(new("acta.pdf", "%PDF-1.7"u8.ToArray()), cancelar.Token));
            Assert.Empty(Directory.GetFiles(raiz, "*", SearchOption.AllDirectories));
        }
        finally
        {
            Directory.Delete(raiz, recursive: true);
        }
    }

    private static (string Raiz, AlmacenDocumental Almacen) Crear()
    {
        string carpeta = Directory.CreateTempSubdirectory("rerum-documentos-").FullName;
        return (carpeta, new(new(carpeta, ""), new ComprobadorArchivosSistema(), 64));
    }
}
