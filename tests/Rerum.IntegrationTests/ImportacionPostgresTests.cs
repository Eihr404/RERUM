using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Configuration;
using Rerum.Application.Importaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Importaciones;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class ImportacionPostgresTests
{
    [PruebaPostgresFact]
    public async Task LibroSinteticoPrevisualizaYRevierteLaImportacionAnteUnFalloDeAuditoria()
    {
        var fixture = new BaseDatosFixture();
        await fixture.InitializeAsync();
        try
        {
            var cuenta = new Usuario
            {
                Cedula = "0102030405",
                Username = "admin.importacion.f2",
                Nombres = "Cuenta sintética",
                Telefono = "000",
                Cargo = "Pruebas",
                Rol = RolUsuario.Admin,
                Activo = true,
                DebeCambiarPassword = false,
                PasswordHash = "cuenta-no-autenticable"
            };
            await using (var datos = fixture.CrearContexto())
            {
                datos.Usuarios.Add(cuenta);
                await datos.SaveChangesAsync();
            }

            var opciones = new ImportacionOptions();
            using var libro = new XLWorkbook();
            var hoja = libro.AddWorksheet(opciones.Hoja);
            hoja.Cell(4, 3).Value = "Activo sintético";
            hoja.Cell(4, 4).Value = "Área sintética de importación";
            hoja.Cell(4, 5).Value = "IMP";
            hoja.Cell(4, 6).Value = "IMP-0001";
            hoja.Cell(5, 4).Value = "Área sintética de importación";
            hoja.Cell(5, 5).Value = "IMP";
            hoja.Cell(5, 6).Value = "IMP-0002";

            using var archivo = new MemoryStream();
            libro.SaveAs(archivo);
            async Task<ResultadoImportacion> EjecutarAsync(bool confirmar)
            {
                archivo.Position = 0;
                await using var contexto = fixture.CrearContexto();
                await using var unidad = new UnidadDeTrabajo(contexto);
                var identidad = new ContextoUsuario();
                identidad.Establecer(cuenta);
                var servicio = new ImportacionService(unidad, identidad, TimeProvider.System,
                    new LectorInventarioExcel(), opciones);
                return confirmar
                    ? await servicio.ConfirmarAsync(archivo, "inventario-sintetico.xlsx")
                    : await servicio.PrevisualizarAsync(archivo, "inventario-sintetico.xlsx");
            }

            var previa = await EjecutarAsync(confirmar: false);
            Assert.Equal("IMP-0001", Assert.Single(previa.FilasValidas).Codigo);
            Assert.Equal(5, Assert.Single(previa.Errores).Fila);
            fixture.ContextoAuditoria.IdUsuario = int.MaxValue;
            await Assert.ThrowsAsync<DbUpdateException>(() => EjecutarAsync(confirmar: true));

            await using var lectura = fixture.CrearContexto();
            Assert.False(await lectura.Productos.AnyAsync());
            Assert.False(await lectura.CategoriasArea.AnyAsync());
            Assert.False(await lectura.Set<Importacion>().AnyAsync());

            fixture.ContextoAuditoria.IdUsuario = cuenta.Id;
            var resultado = await EjecutarAsync(confirmar: true);
            Assert.Equal(1, resultado.FilasOk);
            Assert.Equal(1, resultado.FilasError);
            Assert.Equal("IMP-0001", (await lectura.Productos.SingleAsync()).CodigoBarras);
            Assert.Equal(0, (await EjecutarAsync(confirmar: true)).FilasOk);
            Assert.Equal(1, await lectura.Productos.CountAsync());
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }
}
