using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.ValueObjects;

namespace Rerum.UnitTests.Operaciones;

public sealed class DocumentosOperacionesTests
{
    [Fact]
    public async Task CargaYDescargaExigenQueElDocumentoCoincidaConElPrestamoAutorizado()
    {
        var unidad = new UnidadDeTrabajoOperaciones();
        var solicitante = DatosOperaciones.Cuenta(3, RolUsuario.Asistente);
        solicitante.DebeCambiarPassword = false;
        var tercero = DatosOperaciones.Cuenta(4, RolUsuario.Asistente);
        tercero.DebeCambiarPassword = false;
        unidad.Usuarios.Sembrar(solicitante);
        unidad.Usuarios.Sembrar(tercero);
        unidad.Prestamos.Sembrar(new Prestamo { Id = 10, IdAdmin = solicitante.Id });
        unidad.Prestamos.Sembrar(new Prestamo { Id = 11, IdAdmin = tercero.Id });
        var identidad = new ContextoUsuarioPrueba(solicitante);
        var almacen = new AlmacenPrueba();
        var servicio = new DocumentosOperacionesService(unidad, identidad, almacen, TimeProvider.System);
        var archivo = new ArchivoDocumental("acta.pdf", "%PDF-1.7"u8.ToArray());

        int id = await servicio.AdjuntarPrestamoAsync(10, archivo, CancellationToken.None);
        Assert.Equal(1, unidad.Confirmaciones);
        Assert.Equal(10, Assert.Single(unidad.Documentos.Elementos).IdPrestamo);
        Assert.Equal(archivo.Contenido, (await servicio.DescargarAsync(true, 10, id, CancellationToken.None)).Contenido);
        identidad.Establecer(tercero);
        await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => servicio.DescargarAsync(true, 10, id, CancellationToken.None));
        await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => servicio.DescargarAsync(true, 11, id, CancellationToken.None));
        await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => servicio.AdjuntarPrestamoAsync(10, archivo, CancellationToken.None));
        Assert.Equal(1, almacen.Lecturas);
        Assert.Single(unidad.Documentos.Elementos);
    }

    [Theory]
    [InlineData("adjuntos/./privado.bin")]
    [InlineData("adjuntos./privado.bin")]
    [InlineData("carpeta/archivo.pdf:secreto")]
    public void RutaHistoricaRechazaAliasAmbiguos(string ruta)
        => Assert.Throws<Rerum.Domain.Comun.ReglaNegocioException>(() => RutaDocumento.Crear(ruta));

    private sealed class AlmacenPrueba : IAlmacenDocumental
    {
        private ArchivoDocumental? _archivo;
        public int Lecturas { get; private set; }

        public Task<ArchivoPreparado> PrepararAsync(ArchivoDocumental archivo, CancellationToken ct)
        {
            _archivo = archivo;
            return Task.FromResult(new ArchivoPreparado(archivo.Nombre, "adjuntos/prueba.bin"));
        }

        public Task<ArchivoDocumental> LeerAsync(string nombre, string ruta, CancellationToken ct)
        {
            Lecturas++;
            return Task.FromResult(_archivo!);
        }

        public void Descartar(ArchivoPreparado archivo) => _archivo = null;
    }
}
