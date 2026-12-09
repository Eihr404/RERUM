using Microsoft.EntityFrameworkCore;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Application.Movimientos;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Archivos;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class MovimientosPostgresTests(BaseDatosFixture fixture) : IClassFixture<BaseDatosFixture>
{
    [PruebaPostgresFact]
    public async Task RechazaMovimientoDeDosProductosSiElPrimeroTieneDesfaseDeTallaSinCambiarNingunSaldo()
    {
        string codigoDesfasado;
        string codigoConsistente;
        int adminId;
        int trabajadorId;
        int talla1;
        int talla2;
        int talla3;
        await using (RerumDbContext inicial = fixture.CrearContextoSemillas())
        {
            string sufijo = Guid.NewGuid().ToString("N")[..10];
            codigoDesfasado = $"CAD-ADM-9001-{sufijo}";
            codigoConsistente = $"CAD-ADM-4C0BFF4371BE-{sufijo}";
            Usuario admin = CrearCuenta($"admin.conciliacion.{sufijo}", $"{Random.Shared.Next(100000000, 999999999)}", RolUsuario.Admin);
            var area = new AreaTrabajo { Nombre = $"Conciliación {sufijo}" };
            var trabajador = new Trabajador { AreaTrabajo = area, Identificacion = $"17{sufijo}", Nombres = "Trabajador de prueba", Contacto = "0999999999" };
            var categoria = new CategoriaArea { NombreArea = $"Conciliación {sufijo}", CodigoPrefijo = $"C{sufijo[..8]}" };
            var productoDesfasado = new Producto
            {
                Categoria = categoria,
                CodigoBarras = codigoDesfasado,
                Nombre = "Guantes de protección de prueba",
                Tipo = TipoProducto.Consumible,
                CantidadActual = 75
            };
            var productoConsistente = new Producto
            {
                Categoria = categoria,
                CodigoBarras = codigoConsistente,
                Nombre = "Guantes industriales de prueba",
                Tipo = TipoProducto.Consumible,
                CantidadActual = 93
            };
            var tallaS = new Talla { Nombre = $"S-{sufijo}" };
            var tallaM = new Talla { Nombre = $"M-{sufijo}" };
            var tallaL = new Talla { Nombre = $"L-{sufijo}" };
            inicial.Usuarios.Add(admin);
            inicial.Set<Trabajador>().Add(trabajador);
            inicial.Set<Producto>().AddRange(productoDesfasado, productoConsistente);
            inicial.Set<Talla>().AddRange(tallaS, tallaM, tallaL);
            await inicial.SaveChangesAsync();
            adminId = admin.Id;
            trabajadorId = trabajador.Id;
            talla1 = tallaS.Id;
            talla2 = tallaM.Id;
            talla3 = tallaL.Id;
            inicial.TallasProducto.AddRange(
                new TallaProducto { CodigoBarras = codigoDesfasado, IdTalla = talla1, CantidadTalla = 50 },
                new TallaProducto { CodigoBarras = codigoConsistente, IdTalla = talla2, CantidadTalla = 50 },
                new TallaProducto { CodigoBarras = codigoConsistente, IdTalla = talla3, CantidadTalla = 43 });
            await inicial.SaveChangesAsync();
        }

        fixture.ContextoAuditoria.IdUsuario = adminId;
        await using (RerumDbContext contexto = fixture.CrearContexto())
        {
            Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == adminId);
            ContextoUsuario identidad = new();
            identidad.Establecer(actor);
            var servicio = new MovimientosService(new UnidadDeTrabajo(contexto), identidad, TimeProvider.System,
                new("", ""), new ComprobadorArchivosSistema());

            var error = await Assert.ThrowsAsync<ControlExistenciasCompraException>(() => servicio.RegistrarAsync(
                trabajadorId, TipoMovimiento.Salida,
                [new(codigoDesfasado, 1, [new(talla1, 1)]), new(codigoConsistente, 1, [new(talla2, 1)])],
                null, CancellationToken.None));
            Assert.Equal("control_existencias_inconsistente", error.Codigo);
            Assert.Contains(codigoDesfasado, error.Message, StringComparison.Ordinal);
            Assert.Contains("75", error.Message, StringComparison.Ordinal);
            Assert.Contains("50", error.Message, StringComparison.Ordinal);
            Assert.Contains("diferencia: 25", error.Message, StringComparison.Ordinal);
        }

        await using RerumDbContext verificacion = fixture.CrearContextoSemillas();
        Assert.Equal(75m, await verificacion.Set<Producto>().Where(producto => producto.CodigoBarras == codigoDesfasado)
            .Select(producto => producto.CantidadActual).SingleAsync());
        Assert.Equal(93m, await verificacion.Set<Producto>().Where(producto => producto.CodigoBarras == codigoConsistente)
            .Select(producto => producto.CantidadActual).SingleAsync());
        Assert.Equal(50, await verificacion.TallasProducto.Where(talla => talla.CodigoBarras == codigoDesfasado)
            .Select(talla => talla.CantidadTalla).SingleAsync());
        Assert.Equal(93, await verificacion.TallasProducto.Where(talla => talla.CodigoBarras == codigoConsistente)
            .SumAsync(talla => talla.CantidadTalla));
        Assert.Empty(await verificacion.Set<Movimiento>().Where(movimiento => movimiento.IdTrabajador == trabajadorId).ToListAsync());
        Assert.False(await verificacion.Auditorias.AnyAsync(auditoria => auditoria.IdUsuario == adminId
            && (auditoria.IdEntidad == codigoDesfasado || auditoria.IdEntidad == codigoConsistente)));
    }

    [PruebaPostgresFact]
    public async Task AprobacionConcurrenteDeSalidaPersisteUnSoloEfecto()
    {
        int adminId;
        int asistenteId;
        int trabajadorId;
        const string Codigo = "MOV-001";
        const string CodigoTalla = "MOV-002";
        int talla;
        await using (var contexto = fixture.CrearContexto())
        {
            var admin = CrearCuenta("admin.movimientos", "0102030405", RolUsuario.Admin);
            var asistente = CrearCuenta("asistente.movimientos", "0912345678", RolUsuario.Asistente);
            var area = new AreaTrabajo { Nombre = "Mantenimiento de prueba" };
            var trabajador = new Trabajador
            {
                AreaTrabajo = area,
                Identificacion = "1712345678",
                Nombres = "Trabajador sintético",
                Contacto = "0999999999"
            };
            var categoria = new CategoriaArea { NombreArea = "Movimientos de prueba", CodigoPrefijo = "MOV" };
            var producto = new Producto { Categoria = categoria, CodigoBarras = Codigo, Nombre = "Consumible", Tipo = TipoProducto.Consumible, CantidadActual = 10 };
            var medida = new Medida { Nombre = "Unidad" };
            contexto.Usuarios.AddRange(admin, asistente);
            contexto.Set<Trabajador>().Add(trabajador);
            contexto.Set<Producto>().Add(producto);
            contexto.Set<Medida>().Add(medida);
            var tallaS = new Talla { Nombre = "S" };
            contexto.Set<Talla>().Add(tallaS);
            contexto.Set<Producto>().Add(new Producto
            {
                Categoria = categoria,
                CodigoBarras = CodigoTalla,
                Nombre = "Guantes sintéticos",
                Tipo = TipoProducto.Consumible,
                CantidadActual = 5
            });
            await contexto.SaveChangesAsync();
            adminId = admin.Id;
            asistenteId = asistente.Id;
            trabajadorId = trabajador.Id;
            contexto.MedidasProducto.Add(new() { IdMedida = medida.Id, CodigoBarras = Codigo });
            talla = tallaS.Id;
            contexto.TallasProducto.Add(new() { IdTalla = talla, CodigoBarras = CodigoTalla, CantidadTalla = 5 });
            await contexto.SaveChangesAsync();
        }

        fixture.ContextoAuditoria.IdUsuario = adminId;
        int id;
        await using (var contexto = fixture.CrearContexto())
        {
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new MovimientosService(unidad, await IdentidadAsync(contexto, asistenteId), TimeProvider.System,
                new("", ""), new ComprobadorArchivosSistema());
            var registro = await servicio.RegistrarAsync(trabajadorId, TipoMovimiento.Salida,
                [new(Codigo, 4, [])], null, CancellationToken.None);
            id = registro.Id;
            Assert.Equal(EstadoAprobacion.Pendiente, registro.EstadoAprobacion);
        }

        async Task<bool> ResolverAsync()
        {
            await using var contexto = fixture.CrearContexto();
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new AprobacionesService(unidad, await IdentidadAsync(contexto, adminId), TimeProvider.System);
            try
            {
                await servicio.ResolverAsync(TipoSolicitudAprobacion.Movimiento, id, true);
                return true;
            }
            catch (ReglaNegocioException)
            {
                return false;
            }
        }

        Assert.Single(await Task.WhenAll(ResolverAsync(), ResolverAsync()), aplicado => aplicado);
        await using var verificacion = fixture.CrearContexto();
        Assert.Equal(6m, (await verificacion.Set<Producto>().SingleAsync(item => item.CodigoBarras == Codigo)).CantidadActual);
        Assert.Equal(EstadoAprobacion.Aprobada, (await verificacion.Set<Movimiento>().SingleAsync(item => item.Id == id)).EstadoAprobacion);
        Assert.Single(await verificacion.Auditorias.Where(item => item.Accion == "MOVIMIENTO_SALIDA" && item.IdEntidad == Codigo).ToListAsync());
        Assert.Empty(await verificacion.Set<Compra>().ToListAsync());

        var almacen = new ComprobadorArchivosSistema();
        await using (var contexto = fixture.CrearContexto())
        {
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new MovimientosService(unidad, await IdentidadAsync(contexto, adminId), TimeProvider.System,
                new("", ""), almacen);
            await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() => servicio.RegistrarAsync(trabajadorId, TipoMovimiento.Salida,
                [new(Codigo, 2, []), new(CodigoTalla, 6, [new(talla, 6)])], null, CancellationToken.None));
        }

        await using (var contexto = fixture.CrearContexto())
        {
            Assert.Single(await contexto.Set<Movimiento>().ToListAsync());
            Assert.Equal(6m, (await contexto.Set<Producto>().SingleAsync(item => item.CodigoBarras == Codigo)).CantidadActual);
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new MovimientosService(unidad, await IdentidadAsync(contexto, adminId), TimeProvider.System,
                new("", ""), almacen);
            var mixto = await servicio.RegistrarAsync(trabajadorId, TipoMovimiento.Salida,
                [new(Codigo, 2, []), new(CodigoTalla, 1, [new(talla, 1)])], null, CancellationToken.None);
            Assert.Equal(2, mixto.Detalles.Count);
        }

        await using var resultado = fixture.CrearContexto();
        Assert.Equal(4m, (await resultado.Set<Producto>().SingleAsync(item => item.CodigoBarras == Codigo)).CantidadActual);
        Assert.Equal(4m, (await resultado.Set<Producto>().SingleAsync(item => item.CodigoBarras == CodigoTalla)).CantidadActual);
        Assert.Equal(4, (await resultado.TallasProducto.SingleAsync(item => item.CodigoBarras == CodigoTalla)).CantidadTalla);

        async Task<bool> IntentarSalidaAsync(string codigo, bool porTalla)
        {
            await using var contexto = fixture.CrearContexto();
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new MovimientosService(unidad, await IdentidadAsync(contexto, adminId),
                TimeProvider.System, new("", ""), almacen);
            try
            {
                await servicio.RegistrarAsync(trabajadorId, TipoMovimiento.Salida,
                    [new(codigo, 3, porTalla ? [new(talla, 3)] : [])], null, CancellationToken.None);
                return true;
            }
            catch (CampoCatalogoInvalidoException)
            {
                return false;
            }
        }

        Assert.Single(await Task.WhenAll(IntentarSalidaAsync(Codigo, false), IntentarSalidaAsync(Codigo, false)),
            aplicada => aplicada);
        Assert.Single(await Task.WhenAll(IntentarSalidaAsync(CodigoTalla, true), IntentarSalidaAsync(CodigoTalla, true)),
            aplicada => aplicada);
        await using var saldos = fixture.CrearContexto();
        Assert.Equal(4, await saldos.Set<Movimiento>().CountAsync());
        Assert.Equal(5, await saldos.Set<DetalleMovimiento>().CountAsync());
        Assert.Equal(1m, (await saldos.Set<Producto>().SingleAsync(item => item.CodigoBarras == Codigo)).CantidadActual);
        Assert.Equal(1m, (await saldos.Set<Producto>().SingleAsync(item => item.CodigoBarras == CodigoTalla)).CantidadActual);
        Assert.Equal(1, (await saldos.TallasProducto.SingleAsync(item => item.CodigoBarras == CodigoTalla)).CantidadTalla);
    }

    private static Usuario CrearCuenta(string usuario, string cedula, RolUsuario rol) => new()
    {
        Username = usuario,
        Cedula = cedula,
        Nombres = "Cuenta sintética",
        Telefono = "0999999999",
        Cargo = "Pruebas",
        Rol = rol,
        PasswordHash = "solo-fixture-sintetico",
        Activo = true,
        DebeCambiarPassword = false
    };

    private static async Task<ContextoUsuario> IdentidadAsync(RerumDbContext contexto, int id)
    {
        var identidad = new ContextoUsuario();
        identidad.Establecer(await contexto.Usuarios.SingleAsync(item => item.Id == id));
        return identidad;
    }
}
