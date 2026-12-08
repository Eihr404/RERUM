using Rerum.Application.Configuration;
using Rerum.Application.Importaciones;
using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Operaciones;

public sealed class ImportacionServiceTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PrevisualizarNoGuardaNadaYAvisaAreasNuevas()
    {
        Escenario escenario = new(
            Fila(4, "Silla color beige", "Sala 1", "SL1-ADM", "SL1-ADM-0001"),
            Fila(5, "Mesa", "Sala 9", "SL9-ADM", "SL9-ADM-0002"));

        ResultadoImportacion resultado = await escenario.Servicio().PrevisualizarAsync(Stream.Null, "inventario.xlsx");

        Assert.Equal(2, resultado.FilasTotales);
        Assert.Equal(2, resultado.FilasOk);
        Assert.Equal("COMPLETADA", resultado.Estado);
        Assert.Contains(resultado.Advertencias, advertencia => advertencia.Contains("Sala 9", StringComparison.Ordinal));
        Assert.Empty(escenario.Unidad.Productos.Elementos);
        Assert.Equal(0, escenario.Unidad.Guardados);
    }

    [Fact]
    public async Task ConfirmarCreaProductosActivosYAreasFaltantesEnUnaTransaccion()
    {
        Escenario escenario = new(
            Fila(4, "Silla color beige 25", "Sala 1", "SL1-ADM", "sl1-adm-0001", cantidad: "25"),
            Fila(5, "Mesa", "Sala 9", "SL9-ADM", "SL9-ADM-0002"));

        ResultadoImportacion resultado = await escenario.Servicio().ConfirmarAsync(Stream.Null, "inventario.xlsx");

        Assert.Equal(2, resultado.FilasOk);
        Assert.Equal(2, escenario.Unidad.Productos.Elementos.Count);
        Producto silla = escenario.Unidad.Productos.Elementos[0];
        Assert.Equal("SL1-ADM-0001", silla.CodigoBarras);
        Assert.Equal(TipoProducto.Activo, silla.Tipo);
        Assert.Equal(1, silla.CantidadActual);
        Assert.Equal(1, silla.IdCategoria);
        Assert.Equal("Sala 9", escenario.Unidad.Productos.Elementos[1].Categoria!.NombreArea);
        Assert.Equal(2, escenario.Unidad.CategoriasArea.Elementos.Count);
        Assert.Contains(resultado.Advertencias, advertencia => advertencia.Contains("se normaliza a 1", StringComparison.Ordinal));
        Importacion registro = Assert.Single(escenario.Unidad.Importaciones.Elementos);
        Assert.Equal(EstadoImportacion.Completada, registro.Estado);
        Assert.Equal(1, escenario.Unidad.Confirmaciones);
    }

    [Fact]
    public async Task ImportacionRepetidaNoDuplicaProductos()
    {
        Escenario escenario = new(Fila(4, "Silla", "Sala 1", "SL1-ADM", "SL1-ADM-0001"));
        ImportacionService servicio = escenario.Servicio();
        await servicio.ConfirmarAsync(Stream.Null, "inventario.xlsx");

        ResultadoImportacion segunda = await servicio.ConfirmarAsync(Stream.Null, "inventario.xlsx");

        Assert.Single(escenario.Unidad.Productos.Elementos);
        Assert.Equal(0, segunda.FilasOk);
        Assert.Equal(1, segunda.FilasError);
        Assert.Equal("CON_ERRORES", segunda.Estado);
    }

    [Fact]
    public async Task DetectaErroresPorFilaYColumna()
    {
        Escenario escenario = new(
            Fila(4, "", "Sala 1", "SL1-ADM", "SL1-ADM-0001"),
            Fila(5, "Mesa", "Sala 1", "SL1-ADM", "OTR-ADM-0002"),
            Fila(6, "Mesa", "Sala 1", "SL1-ADM", "SL1-ADM-ABC"),
            Fila(7, "Silla", "Sala 1", "SL1-ADM", "SL1-ADM-0003"),
            Fila(8, "Silla", "Sala 1", "SL1-ADM", "SL1-ADM-0003"),
            Fila(9, "Silla", "Sala 1", "SL1-ADM", "SL1 ADM 0004"));

        ResultadoImportacion resultado = await escenario.Servicio().PrevisualizarAsync(Stream.Null, "inventario.xlsx");

        Assert.Equal(6, resultado.FilasTotales);
        Assert.Equal(1, resultado.FilasOk);
        Assert.Equal(5, resultado.FilasError);
        Assert.Contains(resultado.Errores, error => error.Fila == 4 && error.Columna == "C");
        Assert.Contains(resultado.Errores, error => error.Fila == 5 && error.Mensaje.Contains("prefijo", StringComparison.Ordinal));
        Assert.Contains(resultado.Errores, error => error.Fila == 6 && error.Columna == "F");
        Assert.Contains(resultado.Errores, error => error.Fila == 8 && error.Mensaje.Contains("repetido", StringComparison.Ordinal));
        Assert.Contains(resultado.Errores, error => error.Fila == 9 && error.Columna == "F");
        Assert.Equal(7, Assert.Single(resultado.FilasValidas).Fila);
    }

    [Fact]
    public async Task RechazaCodigosComercialesEHistoricosSinSobrescribir()
    {
        Escenario escenario = new(
            Fila(4, "Silla", "Sala 1", "SL1-ADM", "SL1-ADM-0001"),
            Fila(5, "Mesa", "Sala 1", "SL1-ADM", "SL1-ADM-0002"));
        escenario.Unidad.Productos.Adquisiciones.Add(("OTR-ADM-0001", DateOnly.FromDateTime(Ahora.UtcDateTime), "SL1-ADM-0001"));
        escenario.Unidad.Bajas.Sembrar(new Baja { CodigoBarrasSnapshot = "SL1-ADM-0002" });

        var resultado = await escenario.Servicio().ConfirmarAsync(Stream.Null, "inventario.xlsx");

        Assert.Equal(2, resultado.FilasError);
        Assert.Empty(resultado.FilasValidas);
        Assert.Empty(escenario.Unidad.Productos.Elementos);
    }

    [Fact]
    public async Task ConfirmarConErroresImportaSoloLasFilasValidasYGuardaElDetalle()
    {
        Escenario escenario = new(
            Fila(4, "Silla", "Sala 1", "SL1-ADM", "SL1-ADM-0001"),
            Fila(5, "", "Sala 1", "SL1-ADM", "SL1-ADM-0002"));

        await escenario.Servicio().ConfirmarAsync(Stream.Null, "inventario.xlsx");

        Importacion registro = Assert.Single(escenario.Unidad.Importaciones.Elementos);
        Assert.Equal(EstadoImportacion.ConErrores, registro.Estado);
        Assert.Equal(1, registro.FilasOk);
        Assert.Equal(1, registro.FilasError);
        Assert.Contains("\"Fila\":5", registro.DetalleErrores, StringComparison.Ordinal);
        Assert.Single(escenario.Unidad.Productos.Elementos);
    }

    [Fact]
    public async Task HistorialDevuelveLosErroresGuardados()
    {
        Escenario escenario = new(Fila(4, "", "Sala 1", "SL1-ADM", "SL1-ADM-0001"));
        ImportacionService servicio = escenario.Servicio();
        await servicio.ConfirmarAsync(Stream.Null, "inventario.xlsx");

        IReadOnlyList<ResultadoImportacion> historial = await servicio.HistorialAsync();

        ResultadoImportacion registro = Assert.Single(historial);
        Assert.Equal("Admin 10", registro.Admin);
        Assert.Equal(4, Assert.Single(registro.Errores).Fila);
    }

    [Fact]
    public async Task RechazaArchivoQueNoEsXlsx()
    {
        Escenario escenario = new(Fila(4, "Silla", "Sala 1", "SL1-ADM", "SL1-ADM-0001"));

        await Assert.ThrowsAsync<ArgumentException>(
            () => escenario.Servicio().PrevisualizarAsync(Stream.Null, "inventario.csv"));
    }

    [Fact]
    public async Task RechazaHojaSinFilas()
    {
        Escenario escenario = new();

        await Assert.ThrowsAsync<ArgumentException>(
            () => escenario.Servicio().PrevisualizarAsync(Stream.Null, "inventario.xlsx"));
    }

    [Fact]
    public async Task AsistenteNoPuedeImportar()
    {
        Escenario escenario = new(Fila(4, "Silla", "Sala 1", "SL1-ADM", "SL1-ADM-0001"));

        await Assert.ThrowsAsync<AccesoOperacionDenegadoException>(() => escenario
            .Servicio(DatosOperaciones.Cuenta(20, RolUsuario.Asistente))
            .ConfirmarAsync(Stream.Null, "inventario.xlsx"));
    }

    private static FilaInventarioExcel Fila(
        int numero,
        string descripcion,
        string area,
        string prefijo,
        string codigo,
        string? cantidad = "1")
        => new(numero, numero.ToString(System.Globalization.CultureInfo.InvariantCulture), cantidad, descripcion, area, prefijo, codigo);

    private sealed class Escenario
    {
        private readonly LectorFalso _lector;

        public Escenario(params FilaInventarioExcel[] filas)
        {
            _lector = new LectorFalso(filas);
            Unidad.Usuarios.Sembrar(Administrador);
            Unidad.CategoriasArea.Sembrar(new CategoriaArea { Id = 1, NombreArea = "Sala 1", CodigoPrefijo = "SL1-ADM" });
        }

        public UnidadDeTrabajoOperaciones Unidad { get; } = new();

        public Usuario Administrador { get; } = DatosOperaciones.Cuenta(10, RolUsuario.Admin);

        public ImportacionService Servicio(Usuario? usuario = null)
            => new(
                Unidad,
                new ContextoUsuarioPrueba(usuario ?? Administrador),
                new RelojPrueba(Ahora),
                _lector,
                new ImportacionOptions());
    }

    private sealed class LectorFalso(IReadOnlyList<FilaInventarioExcel> filas) : ILectorInventarioExcel
    {
        public IReadOnlyList<FilaInventarioExcel> Leer(Stream archivo, string hoja, int filaInicial) => filas;
    }
}
