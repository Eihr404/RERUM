using Microsoft.EntityFrameworkCore;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Compras;
using Rerum.Application.Operaciones;
using Rerum.Application.Productos;
using Rerum.Application.Proveedores;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class AdquisicionesPostgresTests(BaseDatosFixture fixture) : IClassFixture<BaseDatosFixture>
{
    [PruebaPostgresFact]
    public async Task ProveedorCompraMixtaYResolucionConcurrenteConservanHistorialYStock()
    {
        int actor;
        int categoria;
        int medida;
        int tallaS;
        int tallaM;
        await using (var contexto = fixture.CrearContexto())
        {
            var usuario = new Usuario
            {
                Cedula = "0102030405",
                Nombres = "Administrador sintético",
                Telefono = "0999999999",
                Cargo = "Administrador",
                Rol = RolUsuario.Admin,
                Username = "admin.adquisiciones",
                PasswordHash = "hash-fixture-sintetico",
                Activo = true,
                DebeCambiarPassword = false
            };
            var area = new CategoriaArea { NombreArea = "Adquisiciones", CodigoPrefijo = "ADQ" };
            contexto.Usuarios.Add(usuario);
            contexto.Set<CategoriaArea>().Add(area);
            var unidadMedida = new Medida { Nombre = "Unidad" };
            var pequena = new Talla { Nombre = "S" };
            var mediana = new Talla { Nombre = "M" };
            contexto.Set<Medida>().Add(unidadMedida);
            contexto.Set<Talla>().AddRange(pequena, mediana);
            await contexto.SaveChangesAsync();
            actor = usuario.Id;
            categoria = area.Id;
            medida = unidadMedida.Id;
            tallaS = pequena.Id;
            tallaM = mediana.Id;
        }

        fixture.ContextoAuditoria.IdUsuario = actor;
        var fecha = new DateOnly(2026, 12, 7);
        int proveedor;
        await using (var contexto = fixture.CrearContexto())
        {
            var identidad = await IdentidadAsync(contexto, actor);
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new ProveedoresService(unidad, identidad);
            var area = await servicio.CrearAreaAsync("Materiales", CancellationToken.None);
            var datos = new DatosProveedor(area.Id, "PRUEBA", "Proveedor sintético", "0999999999", null, null, 3);
            var alta = await servicio.GuardarAsync(null, datos, CancellationToken.None);
            proveedor = alta.Id;
        }

        await using (var contexto = fixture.CrearContexto())
        {
            var identidad = await IdentidadAsync(contexto, actor);
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new ProveedoresService(unidad, identidad);
            var alta = await contexto.Set<Proveedor>().SingleAsync();
            var datos = new DatosProveedor(alta.IdAreaProveedor, alta.Codigo, "Proveedor editado", alta.Telefono, null, null, null);
            await Assert.ThrowsAsync<CodigoProveedorDuplicadoException>(() => servicio.GuardarAsync(null, datos, CancellationToken.None));
        }

        await using (var contexto = fixture.CrearContexto())
        {
            var identidad = await IdentidadAsync(contexto, actor);
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new ProveedoresService(unidad, identidad);
            var alta = await contexto.Set<Proveedor>().SingleAsync();
            var editado = await servicio.GuardarAsync(proveedor,
                new(alta.IdAreaProveedor, "PRUEBA", "Proveedor editado", "0999999999", null, null, null), CancellationToken.None);
            Assert.Equal(proveedor, editado.Id);
        }

        AltaEnCompra Nuevo(string nombre, TipoProducto tipo, string? alterno = null)
            => new(categoria, nombre, tipo, null, null, null, 0, null, alterno,
                tipo == TipoProducto.Consumible ? medida : null, []);

        string consumible;
        string activo;
        string guantes;
        await using (var contexto = fixture.CrearContexto())
        {
            await using var unidad = new UnidadDeTrabajo(contexto);
            var service = new ComprasService(unidad, await IdentidadAsync(contexto, actor), new(unidad), TimeProvider.System);
            var confirmada = await service.RegistrarAsync(proveedor, fecha,
                [new(null, 4, 2, Nuevo("Consumible", TipoProducto.Consumible, "COMERCIAL-1")),
                 new(null, 1, 10, Nuevo("Activo", TipoProducto.Activo)),
                 new(null, 3, 2, Nuevo("Guantes", TipoProducto.Consumible) with
                 { Medida = null, Tallas = [new(tallaS, 1), new(tallaM, 2)] })], true, CancellationToken.None);
            Assert.Equal(EstadoCompra.Aprobada, confirmada.Estado);
            Assert.Equal(24m, confirmada.Monto);
            Assert.Equal(3, confirmada.Detalles.Count);
            consumible = confirmada.Detalles.Single(item => item.Producto?.Nombre == "Consumible").CodigoBarras;
            activo = confirmada.Detalles.Single(item => item.Producto?.Nombre == "Activo").CodigoBarras;
            guantes = confirmada.Detalles.Single(item => item.Producto?.Nombre == "Guantes").CodigoBarras;
        }

        int pendiente;
        await using (var contexto = fixture.CrearContexto())
        {
            await using var unidad = new UnidadDeTrabajo(contexto);
            var service = new ComprasService(unidad, await IdentidadAsync(contexto, actor), new(unidad), TimeProvider.System);
            var compra = await service.RegistrarAsync(proveedor, fecha, [new(consumible, 3, 2, null)], false, CancellationToken.None);
            Assert.Equal(EstadoCompra.Pendiente, compra.Estado);
            pendiente = compra.Id;
            Assert.Equal(4m, (await contexto.Set<Producto>().SingleAsync(item => item.CodigoBarras == consumible)).CantidadActual);
        }

        async Task<bool> AprobarAsync()
        {
            await using var contexto = fixture.CrearContexto();
            await using var unidad = new UnidadDeTrabajo(contexto);
            var aprobaciones = new AprobacionesService(unidad, await IdentidadAsync(contexto, actor), TimeProvider.System);
            try
            {
                await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Compra, pendiente, true);
                return true;
            }
            catch (ReglaNegocioException)
            {
                return false;
            }
        }

        Assert.Single(await Task.WhenAll(AprobarAsync(), AprobarAsync()), aplicado => aplicado);
        await using (var contexto = fixture.CrearContexto())
        {
            await using var unidad = new UnidadDeTrabajo(contexto);
            var service = new ComprasService(unidad, await IdentidadAsync(contexto, actor), new(unidad), TimeProvider.System);
            await Assert.ThrowsAsync<Rerum.Application.Catalogos.CampoCatalogoInvalidoException>(() => service.RegistrarAsync(proveedor, fecha,
                [new(null, 1, 1, Nuevo("Alta revertida", TipoProducto.Activo)), new(null, 1, 1, Nuevo("Duplicado", TipoProducto.Activo, "COMERCIAL-1"))],
                true, CancellationToken.None));
        }

        async Task<string?> CrearConCodigoComercialAsync()
        {
            await using var contexto = fixture.CrearContexto();
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new ComprasService(unidad, await IdentidadAsync(contexto, actor), new(unidad), TimeProvider.System);
            try
            {
                var compra = await servicio.RegistrarAsync(proveedor, fecha,
                    [new(null, 1, 1, Nuevo("Concurrente", TipoProducto.Activo, "MARCA-COMPARTIDA"))], true, CancellationToken.None);
                return Assert.Single(compra.Detalles).CodigoBarras;
            }
            catch (Rerum.Application.Catalogos.CampoCatalogoInvalidoException error) when (error.Campo == "CodigoProveedor")
            {
                return null;
            }
        }

        var nueva = Assert.Single((await Task.WhenAll(CrearConCodigoComercialAsync(), CrearConCodigoComercialAsync())).OfType<string>());
        Assert.NotEqual(activo, nueva);
        Assert.Matches("^ADQ-[A-F0-9]{12}$", nueva);
        int compraTallas;
        int detalleTallas;
        await using (var contexto = fixture.CrearContexto())
        {
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new ComprasService(unidad, await IdentidadAsync(contexto, actor), new(unidad), TimeProvider.System);
            var pendienteTallas = await servicio.RegistrarAsync(proveedor, fecha,
                [new(guantes, 4, 2, null)], false, CancellationToken.None);
            compraTallas = pendienteTallas.Id;
            detalleTallas = Assert.Single(pendienteTallas.Detalles).Id;
            Assert.Equal(3, await contexto.TallasProducto.Where(item => item.CodigoBarras == guantes).SumAsync(item => item.CantidadTalla));
        }

        async Task<bool> AprobarTallasAsync()
        {
            await using var contexto = fixture.CrearContexto();
            await using var unidad = new UnidadDeTrabajo(contexto);
            var servicio = new ComprasService(unidad, await IdentidadAsync(contexto, actor), new(unidad), TimeProvider.System);
            try
            {
                await servicio.AprobarConDistribucionAsync(compraTallas,
                    [new(detalleTallas, [new(tallaS, 4)])], CancellationToken.None);
                return true;
            }
            catch (ReglaNegocioException)
            {
                return false;
            }
        }

        Assert.Single(await Task.WhenAll(AprobarTallasAsync(), AprobarTallasAsync()), aplicado => aplicado);
        await using var comprobacion = fixture.CrearContexto();
        Assert.Equal(7m, (await comprobacion.Set<Producto>().SingleAsync(item => item.CodigoBarras == consumible)).CantidadActual);
        Assert.Equal(1m, (await comprobacion.Set<Producto>().SingleAsync(item => item.CodigoBarras == activo)).CantidadActual);
        Assert.Equal(7, await comprobacion.TallasProducto.Where(item => item.CodigoBarras == guantes).SumAsync(item => item.CantidadTalla));
        Assert.Equal(4, await comprobacion.Set<Compra>().CountAsync());
        Assert.True(await comprobacion.CodigosProveedorProducto.AnyAsync(item => item.CodigoProveedor == "COMERCIAL-1" && item.CodigoBarras == consumible));
        Assert.True(await comprobacion.Auditorias.AnyAsync(item => item.Entidad == "compra" && item.IdUsuario == actor));
        Assert.Equal(7m, (await comprobacion.Set<Producto>().SingleAsync(item => item.CodigoBarras == guantes)).CantidadActual);
        Assert.Single(await comprobacion.Auditorias.Where(item => item.Accion == "COMPRA_REPOSICION_TALLA" && item.IdEntidad == guantes).ToListAsync());
        Assert.Equal(2, await comprobacion.Auditorias.CountAsync(item =>
            item.Accion == "ALTA_COMPRA_TALLA" && item.IdEntidad == guantes && item.IdUsuario == actor));
    }

    private static async Task<ContextoUsuario> IdentidadAsync(RerumDbContext contexto, int id)
    {
        var identidad = new ContextoUsuario();
        identidad.Establecer(await contexto.Usuarios.SingleAsync(item => item.Id == id));
        return identidad;
    }
}
