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
            "INSERT INTO producto (codigo_barras, id_categoria, prod_nombre, tipo, cantidad_actual, stock_minimo) " +
            "SELECT 'IND-3', id_categoria, 'Activo finalizado', FALSE, 1, 0 FROM categoria_area WHERE codigo_prefijo = 'IND'");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO producto (codigo_barras, id_categoria, prod_nombre, tipo, cantidad_actual, stock_minimo) " +
            "SELECT 'IND-4', id_categoria, 'Sin tallas', TRUE, 2, 0 FROM categoria_area WHERE codigo_prefijo = 'IND' " +
            "UNION ALL SELECT 'IND-5', id_categoria, 'Por unidad', TRUE, 2, 0 FROM categoria_area WHERE codigo_prefijo = 'IND'; " +
            "INSERT INTO medida (med_nombre) VALUES ('Unidad indicadores'); " +
            "INSERT INTO medi_d_prod (id_unidad, codigo_barras) " +
            "SELECT id_unidad, 'IND-5' FROM medida WHERE med_nombre = 'Unidad indicadores'");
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
            "INSERT INTO prestamo (id_trabajador, id_admin, id_estado, fecha_hora_salida, fecha_hora_limite, estado_aprobacion, fecha_hora_devolucion) " +
            "SELECT t.id_trabajador, a.id_admin, e.id_estado, '2026-01-13T10:00:00Z'::timestamptz, '2026-01-14T10:00:00Z'::timestamptz, 'APROBADA', NULL::timestamptz " +
            "FROM trabajadores t, administracion a, estado_prestamo e WHERE t.identificacion = '9999999998' AND a.username = 'indicadores.test' AND e.es_pres_desc = 'FINALIZADO' " +
            "UNION ALL SELECT t.id_trabajador, a.id_admin, e.id_estado, '2026-01-15T10:00:00Z'::timestamptz, '2026-01-16T10:00:00Z'::timestamptz, 'RECHAZADA', NULL::timestamptz " +
            "FROM trabajadores t, administracion a, estado_prestamo e WHERE t.identificacion = '9999999998' AND a.username = 'indicadores.test' AND e.es_pres_desc = 'FINALIZADO'");
        await contexto.Database.ExecuteSqlRawAsync(
            "UPDATE prestamo SET fecha_hora_autorizacion = fecha_hora_salida WHERE fecha_hora_salida IN ('2026-01-05T10:00:00Z'::timestamptz, '2026-01-07T10:00:00Z'::timestamptz); " +
            "UPDATE prestamo SET fecha_hora_devolucion = '2026-01-09T18:00:00Z'::timestamptz WHERE fecha_hora_salida = '2026-01-07T10:00:00Z'::timestamptz");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO prest_d_produc (id_prestamo, codigo_barras) " +
            "SELECT id_prestamo, 'IND-1' FROM prestamo WHERE fecha_hora_salida IN ('2026-01-05T10:00:00Z'::timestamptz, '2026-01-07T10:00:00Z'::timestamptz) " +
            "UNION ALL SELECT id_prestamo, 'IND-3' FROM prestamo WHERE fecha_hora_salida = '2026-01-13T10:00:00Z'::timestamptz " +
            "UNION ALL SELECT id_prestamo, 'IND-2' FROM prestamo WHERE fecha_hora_salida = '2026-01-15T10:00:00Z'::timestamptz");
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO talla (talla_nombre) VALUES ('Indicador XS'), ('Indicador S'); " +
            "INSERT INTO talla_producto (id_talla, codigo_barras, cantidad_talla) " +
            "SELECT id_talla, 'IND-2', 2 FROM talla WHERE talla_nombre = 'Indicador XS' " +
            "UNION ALL SELECT id_talla, 'IND-2', 3 FROM talla WHERE talla_nombre = 'Indicador S'; " +
            "INSERT INTO fecha (codigo_barras, adquisicion, caducidad) VALUES " +
            "('IND-2', CURRENT_DATE - 30, CURRENT_DATE - 10), ('IND-2', CURRENT_DATE - 3, CURRENT_DATE + 10)");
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

        Assert.Equal(5, resultado.ProductosActivos);
        Assert.Equal(1, resultado.ProductosBajoMinimo);
        Assert.Equal(1, resultado.UsuariosActivos);
        Assert.Equal(1, resultado.TrabajadoresActivos);
        Assert.Equal(5, resultado.PrestamosEnPeriodo);
        Assert.Equal(3, resultado.PrestamosAprobadosEnPeriodo);
        Assert.Equal(1, resultado.DevolucionesEnPeriodo);
        Assert.Equal(1, resultado.PrestamosPendientes);
        Assert.Equal(1, resultado.PrestamosAtrasados);
        Assert.Equal(2, resultado.BajasEnPeriodo);
        Assert.Equal(1, resultado.BajasFisicas);
        Assert.Equal(1, resultado.BajasLogicas);
        Assert.Equal(1, resultado.BajasPendientes);

        var usuario = await contexto.Usuarios.AsNoTracking().SingleAsync(item => item.Username == "indicadores.test");
        var inicioAdmin = await servicio.ObtenerInicioAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), usuario.Id,
            administrador: true);
        var inicioAsistente = await servicio.ObtenerInicioAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), usuario.Id,
            administrador: false);
        Assert.Equal(1, inicioAdmin.ActivosPrestados);
        Assert.Equal(1, inicioAdmin.ActivosDisponibles);
        Assert.Equal(0, inicioAdmin.ActivosNoDisponibles);
        Assert.Equal(1, inicioAdmin.PrestamosAtrasados);
        Assert.Equal(2, inicioAdmin.SolicitudesPendientes);
        Assert.Equal(1, inicioAsistente.SolicitudesPendientes);
        Assert.Empty(inicioAsistente.DiferenciasInventario);
        Assert.Equal(1, inicioAdmin.ProductosCaducados);
        Assert.Equal(1, inicioAdmin.ProductosPorCaducar);
        Assert.Contains(inicioAdmin.ActividadReciente, item => item.Tipo == "Pr\u00E9stamo");
        Assert.Contains(inicioAdmin.ActividadReciente, item => item.Tipo == "Devoluci\u00F3n");
        var diferencia = Assert.Single(inicioAdmin.DiferenciasInventario);
        Assert.Equal("IND-2", diferencia.Codigo);
        Assert.Equal("Consumible", diferencia.Nombre);
        Assert.Equal(1m, diferencia.StockGeneral);
        Assert.Equal(5m, diferencia.SumaTallas);
        Assert.Equal(-4m, diferencia.Diferencia);
        Assert.Equal(1m, (await contexto.Productos.AsNoTracking().SingleAsync(item => item.CodigoBarras == "IND-2")).CantidadActual);
        Assert.Equal(5, await contexto.TallasProducto.AsNoTracking().Where(item => item.CodigoBarras == "IND-2")
            .SumAsync(item => item.CantidadTalla));
    }

    [PruebaPostgresFact]
    public async Task InicioCompletaSieteDiasConCerosYReportesConsultanElEsquemaVigente()
    {
        await using var contexto = _fixture.CrearContexto();
        var servicio = new IndicadoresService(contexto, ZonaHorariaRerum.Desde("America/Guayaquil"), TimeProvider.System);
        DateOnly desde = new(2026, 1, 1), hasta = new(2026, 1, 7);

        var inicio = await servicio.ObtenerInicioAsync(desde, hasta, 1, administrador: true);
        var reportes = await servicio.ObtenerReportesAsync(desde, hasta);

        Assert.Equal(7, inicio.Actividad.Count);
        Assert.All(inicio.Actividad, punto =>
        {
            Assert.Equal(0, punto.Prestamos);
            Assert.Equal(0, punto.Devoluciones);
        });
        Assert.Equal(0, inicio.TotalActivos);
        Assert.Equal(0, inicio.ProductosAgotados);
        Assert.Empty(inicio.AlertasStock);
        Assert.Equal(desde, reportes.Desde);
        Assert.Equal(hasta, reportes.Hasta);
        Assert.Empty(reportes.ConsumoPorProducto);
        Assert.Empty(reportes.ComprasPorProveedor);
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

    [Fact]
    public void ExportacionTipadaConservaCantidadesEImportesComoNumeros()
    {
        var exportador = new ExportadorExcelClosedXml();
        byte[] bytes = exportador.ExportarTablaConTipos("Reporte", ["Concepto", "Valor", "Registros"],
            [(IReadOnlyList<object?>)["Compra", 12.50m, 2]]);

        using var libro = new XLWorkbook(new MemoryStream(bytes));
        IXLWorksheet hoja = libro.Worksheet("Reporte");
        Assert.Equal("Compra", hoja.Cell(2, 1).GetString());
        Assert.Equal(12.50m, hoja.Cell(2, 2).GetValue<decimal>());
        Assert.Equal(2, hoja.Cell(2, 3).GetValue<int>());
        Assert.False(hoja.Cell(2, 2).HasFormula);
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
