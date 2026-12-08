using System.Net;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Configuration;
using Rerum.Infrastructure.Exportacion;
using Rerum.Infrastructure.Indicadores;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

public sealed class IndicadoresTests : IClassFixture<BaseDatosFixture>
{
    private readonly BaseDatosFixture _fixture;

    public IndicadoresTests(BaseDatosFixture fixture) => _fixture = fixture;

    [PruebaPostgresFact]
    public async Task ResumenDevuelveConteosCeroEnPeriodoValido()
    {
        await using var contexto = _fixture.CrearContexto();
        var servicio = new IndicadoresService(
            contexto,
            ZonaHorariaRerum.Desde("America/Guayaquil"),
            TimeProvider.System);

        var resultado = await servicio.ObtenerResumenAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Equal(0, resultado.ProductosActivos);
        Assert.Equal(0, resultado.PrestamosEnPeriodo);
        Assert.Equal(0, resultado.BajasEnPeriodo);
    }

    [PruebaPostgresFact]
    public async Task ResumenCuentaOperacionesPorPeriodoYEstado()
    {
        await using var contexto = _fixture.CrearContexto();
        await using var transaccion = await contexto.Database.BeginTransactionAsync();
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO administracion (cedula, nombres_admin, telefono_admin, cargo, rol_db, username, password_hash) " +
            "VALUES ('9999999999', 'Usuario de prueba', '000', 'Administrador', 'r_admin', 'indicadores.test', 'hash-prueba')");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO area_trabajo (area_trab_nombre) VALUES ('Área de prueba')");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO trabajadores (id_area_trab, identificacion, trab_nombres, contacto) " +
            "VALUES ((SELECT id_area_trab FROM area_trabajo WHERE area_trab_nombre = 'Área de prueba'), '9999999998', 'Trabajador de prueba', '000')");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO categoria_area (nombre_area, codigo_prefijo) VALUES ('Área indicadores', 'IND')");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO producto (codigo_barras, id_categoria, prod_nombre, tipo, cantidad_actual, stock_minimo) " +
            "VALUES ('IND-1', (SELECT id_categoria FROM categoria_area WHERE nombre_area = 'Área indicadores'), 'Activo', FALSE, 1, 0), " +
            "('IND-2', (SELECT id_categoria FROM categoria_area WHERE nombre_area = 'Área indicadores'), 'Consumible', TRUE, 1, 5)");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO prestamo (id_trabajador, id_admin, id_estado, fecha_hora_salida, fecha_hora_limite, estado_aprobacion, fecha_hora_devolucion) " +
            "SELECT t.id_trabajador, a.id_admin, e.id_estado, '2026-01-05T10:00:00Z'::timestamptz, '2026-01-06T22:30:00Z'::timestamptz, 'APROBADA', NULL::timestamptz " +
            "FROM trabajadores t, administracion a, estado_prestamo e WHERE t.identificacion = '9999999998' " +
            "AND a.username = 'indicadores.test' AND e.es_pres_desc = 'PENDIENTE' " +
            "UNION ALL SELECT t.id_trabajador, a.id_admin, e.id_estado, '2026-01-07T10:00:00Z'::timestamptz, '2026-01-08T22:30:00Z'::timestamptz, 'APROBADA', '2026-01-08T18:00:00Z'::timestamptz " +
            "FROM trabajadores t, administracion a, estado_prestamo e WHERE t.identificacion = '9999999998' " +
            "AND a.username = 'indicadores.test' AND e.es_pres_desc = 'FINALIZADO' " +
            "UNION ALL SELECT t.id_trabajador, a.id_admin, e.id_estado, '2026-01-09T10:00:00Z'::timestamptz, '2026-01-10T22:30:00Z'::timestamptz, 'PENDIENTE', NULL::timestamptz " +
            "FROM trabajadores t, administracion a, estado_prestamo e WHERE t.identificacion = '9999999998' " +
            "AND a.username = 'indicadores.test' AND e.es_pres_desc = 'PENDIENTE'");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO baja (id_admin, codigo_barras, codigo_barras_snapshot, nombre_producto_snapshot, fecha_baja, tipo_baja, estado_aprobacion) " +
            "SELECT id_admin, NULL, 'IND-1', 'Activo', '2026-01-11T10:00:00Z'::timestamptz, 'FISICA', 'APROBADA' " +
            "FROM administracion WHERE username = 'indicadores.test' " +
            "UNION ALL SELECT id_admin, 'IND-2', 'IND-2', 'Consumible', '2026-01-12T10:00:00Z'::timestamptz, 'LOGICA', 'PENDIENTE' " +
            "FROM administracion WHERE username = 'indicadores.test'");

        var servicio = new IndicadoresService(
            contexto,
            ZonaHorariaRerum.Desde("America/Guayaquil"),
            TimeProvider.System);
        var resultado = await servicio.ObtenerResumenAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Equal(2, resultado.ProductosActivos);
        Assert.Equal(1, resultado.ProductosBajoMinimo);
        Assert.Equal(1, resultado.UsuariosActivos);
        Assert.Equal(1, resultado.TrabajadoresActivos);
        Assert.Equal(3, resultado.PrestamosEnPeriodo);
        Assert.Equal(2, resultado.PrestamosAprobadosEnPeriodo);
        Assert.Equal(1, resultado.DevolucionesEnPeriodo);
        Assert.Equal(1, resultado.PrestamosPendientes);
        Assert.Equal(1, resultado.PrestamosAtrasados);
        Assert.Equal(2, resultado.BajasEnPeriodo);
        Assert.Equal(1, resultado.BajasFisicas);
        Assert.Equal(1, resultado.BajasLogicas);
        Assert.Equal(1, resultado.BajasPendientes);
    }

}

public sealed class IndicadoresSinBaseTests
{
    [Fact]
    public async Task ResumenRechazaUnRangoInvertido()
    {
        var opciones = new DbContextOptionsBuilder<RerumDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=sin_conexion;Username=prueba").Options;
        await using var contexto = new RerumDbContext(opciones);
        var servicio = new IndicadoresService(contexto, ZonaHorariaRerum.Desde(null), TimeProvider.System);

        await Assert.ThrowsAsync<ArgumentException>(() => servicio.ObtenerResumenAsync(
            new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 31)));
    }

    [Fact]
    public void ExportacionEsXlsxYConservaValoresDeTextoComoTexto()
    {
        var exportador = new ExportadorExcelClosedXml();
        byte[] bytes = exportador.ExportarTabla("Indicadores", ["Indicador", "Valor"],
            [["=HYPERLINK(\"https://ejemplo.invalid\")", "3"]]);

        using var flujo = new MemoryStream(bytes);
        using var libro = new XLWorkbook(flujo);
        IXLCell celda = libro.Worksheet("Indicadores").Cell(2, 1);

        Assert.Equal("=HYPERLINK(\"https://ejemplo.invalid\")", celda.GetString());
        Assert.False(celda.HasFormula);
        Assert.Equal("3", libro.Worksheet("Indicadores").Cell(2, 2).GetString());
    }
}

public sealed class IndicadoresApiTests
{
    [Fact]
    public async Task EndpointDeIndicadoresExigeAutenticacion()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), $"rerum-indicadores-api-{Guid.NewGuid():N}");
        try
        {
            using var https = new ServidorHttpsPruebas();
            await using WebApplication app = Program.CrearAplicacion(
            [
                $"--Archivos:Imagenes={Path.Combine(carpeta, "imagenes")}",
                $"--Archivos:Documentos={Path.Combine(carpeta, "documentos")}",
                $"--Respaldos:Carpeta={Path.Combine(carpeta, "respaldos")}"
            ], https.Configurar);
            await app.StartAsync();
            using var cliente = https.CrearCliente(app);

            using HttpResponseMessage respuesta = await cliente.GetAsync(
                "/indicadores/resumen?desde=2026-01-01&hasta=2026-01-31");

            Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
            await app.StopAsync();
        }
        finally
        {
            if (Directory.Exists(carpeta))
            {
                Directory.Delete(carpeta, recursive: true);
            }
        }
    }
}
