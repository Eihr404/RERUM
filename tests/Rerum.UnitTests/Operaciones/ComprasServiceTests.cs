using System.Text.Json;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Auditorias;
using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Operaciones;

public sealed class ComprasServiceTests
{
    private static readonly DateOnly Fecha = new(2026, 12, 7);

    [Fact]
    public async Task RegistroPendienteSumaMontosYLaAprobacionSoloIngresaStockUnaVez()
    {
        var (unidad, usuario, compras) = Crear();
        var primero = new Producto { CodigoBarras = "C1", CantidadActual = 3, Tipo = TipoProducto.Consumible };
        var segundo = new Producto { CodigoBarras = "C2", CantidadActual = 5, Tipo = TipoProducto.Consumible };
        unidad.Productos.Sembrar(primero);
        unidad.Productos.Sembrar(segundo);
        unidad.Productos.Unidades["C1"] = new() { Id = 1, Nombre = "Litro" };
        unidad.Productos.Unidades["C2"] = new() { Id = 1, Nombre = "Litro" };

        var compra = await compras.RegistrarAsync(1, Fecha, [new("C1", 1.25m, 0.50m, null), new("C2", 1, 2, null)],
            false, CancellationToken.None);
        Assert.Equal(2.63m, compra.Monto);
        Assert.Equal(EstadoCompra.Pendiente, compra.Estado);
        Assert.Equal(3m, primero.CantidadActual);
        Assert.Empty(unidad.Productos.Adquisiciones);

        var aprobaciones = new AprobacionesService(unidad, usuario, TimeProvider.System);
        await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Compra, compra.Id, true);
        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Compra, compra.Id, true));
        Assert.Equal(4.25m, primero.CantidadActual);
        Assert.Equal(6m, segundo.CantidadActual);
        Assert.Equal(2, unidad.Productos.Adquisiciones.Count);
        Assert.Contains("INVENTARIO_ACTIVOS:1", unidad.Bloqueos);
        Assert.Equal(1, unidad.Reversiones);
    }

    [Fact]
    public async Task AltasConfirmadasCreanDosActivosConIdentidadesIndividuales()
    {
        var (unidad, _, compras) = Crear();
        AltaEnCompra activo = new(1, "Equipo", TipoProducto.Activo,
            null, null, null, 0, null, "ALT-1", null, []);
        var compra = await compras.RegistrarAsync(1, Fecha,
            [new(null, 1, 1, activo), new(null, 1, 2, activo with { Alternativo = null })],
            true, CancellationToken.None);
        Assert.Equal(EstadoCompra.Aprobada, compra.Estado);
        Assert.Equal(2, compra.Detalles.Select(item => item.CodigoBarras).Distinct(StringComparer.Ordinal).Count());
        Assert.All(compra.Detalles, item => Assert.Matches("^AREA-[A-F0-9]{12}$", item.CodigoBarras));
        Assert.All(unidad.Productos.Elementos, item => Assert.Equal(1m, item.CantidadActual));
        Assert.Contains(unidad.Productos.Adquisiciones, item => item.Alternativo == "ALT-1");
        Assert.Equal(1, unidad.Confirmaciones);
    }

    [Fact]
    public async Task RechazaCantidadesInvalidasActivosExistentesYAltasSinConfirmar()
    {
        var (unidad, _, compras) = Crear();
        unidad.Productos.Sembrar(new() { CodigoBarras = "ACTIVO", CantidadActual = 1, Tipo = TipoProducto.Activo });
        AltaEnCompra alta = new(1, "Equipo", TipoProducto.Activo,
            null, null, null, 0, null, null, null, []);
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            compras.RegistrarAsync(1, Fecha, [new(null, 1, 2, alta)], false, CancellationToken.None));
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            compras.RegistrarAsync(1, Fecha, [new(null, 2, 2, alta)], true, CancellationToken.None));
        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            compras.RegistrarAsync(1, Fecha, [new("ACTIVO", 1, 2, null)], false, CancellationToken.None));
        Assert.Empty(unidad.Compras.Elementos);
        Assert.Equal(1m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
    }

    [Fact]
    public async Task AltaDeConsumibleConTallasConservaUnCodigoYSumaInventario()
    {
        var (unidad, _, compras) = Crear();
        AltaEnCompra alta = new(1, "Guantes", TipoProducto.Consumible, null, null, null, 0, null, null,
            null, [new(1, 10), new(2, 30)]);
        var compra = await compras.RegistrarAsync(1, Fecha, [new(null, 40, 2, alta)], true, CancellationToken.None);
        var producto = Assert.Single(unidad.Productos.Elementos);
        Assert.Equal(40m, producto.CantidadActual);
        Assert.Equal(40L, unidad.Productos.TallasProducto[producto.CodigoBarras].Sum(item => (long)item.Cantidad));
        Assert.Equal(producto.CodigoBarras, Assert.Single(compra.Detalles).CodigoBarras);
        Assert.False(unidad.Productos.Unidades.ContainsKey(producto.CodigoBarras));
        Assert.Equal(2, unidad.Auditoria.Elementos.Count);
        foreach (var evento in unidad.Auditoria.Elementos)
        {
            Assert.Equal("ALTA_COMPRA_TALLA", evento.Accion);
            Assert.Equal(1, evento.IdUsuario);
            Assert.Equal(producto.CodigoBarras, evento.IdEntidad);
            using var antes = JsonDocument.Parse(evento.DatosAntes!);
            using var despues = JsonDocument.Parse(evento.DatosDespues!);
            Assert.Equal(0, antes.RootElement.GetProperty("cantidadTalla").GetInt32());
            Assert.Equal(compra.Id, despues.RootElement.GetProperty("idCompra").GetInt32());
            Assert.Equal(40, despues.RootElement.GetProperty("cantidadActual").GetInt32());
            var talla = despues.RootElement.GetProperty("idTalla").GetInt32();
            Assert.Equal(talla == 1 ? 10 : 30, despues.RootElement.GetProperty("cantidadAdquirida").GetInt32());
        }
        var pendiente = await compras.RegistrarAsync(1, Fecha, [new(producto.CodigoBarras, 5, 2, null)], false, CancellationToken.None);
        Assert.Single(pendiente.Detalles).Id = 11;
        Assert.Equal(EstadoCompra.Pendiente, pendiente.Estado);
        Assert.Equal(40m, producto.CantidadActual);
        await compras.AprobarConDistribucionAsync(pendiente.Id, [new(11, [new(2, 2), new(3, 3)])], CancellationToken.None);
        Assert.Equal(EstadoCompra.Aprobada, pendiente.Estado);
        Assert.Equal(45m, producto.CantidadActual);
        var tallas = unidad.Productos.TallasProducto[producto.CodigoBarras];
        Assert.Equal(45L, tallas.Sum(item => (long)item.Cantidad));
        Assert.Equal(32, tallas.Single(item => item.IdTalla == 2).Cantidad);
        Assert.Equal(3, tallas.Single(item => item.IdTalla == 3).Cantidad);
        Assert.Equal(2, unidad.Auditoria.Elementos.Count(item => item.Accion == "COMPRA_REPOSICION_TALLA"));
        await Assert.ThrowsAsync<ReglaNegocioException>(() => compras.AprobarConDistribucionAsync(
            pendiente.Id, [new(11, [new(2, 5)])], CancellationToken.None));
        Assert.Equal(45m, producto.CantidadActual);
    }

    [Fact]
    public async Task AprobacionMixtaValidaTodosLosDetallesAntesDeAplicar()
    {
        var (unidad, _, compras) = Crear();
        unidad.Productos.Sembrar(new() { CodigoBarras = "A-MEDIDA", CantidadActual = 10, Tipo = TipoProducto.Consumible });
        unidad.Productos.Unidades["A-MEDIDA"] = new() { Id = 1, Nombre = "Litro" };
        string[] codigosPorTalla = ["B-TALLA", "C-TALLA"];
        foreach (string codigo in codigosPorTalla)
        {
            unidad.Productos.Sembrar(new() { CodigoBarras = codigo, CantidadActual = 5, Tipo = TipoProducto.Consumible });
            unidad.Productos.TallasProducto[codigo] = [new(1, 5)];
        }

        var compra = await compras.RegistrarAsync(1, Fecha,
            [new("A-MEDIDA", 2.5m, 1, null), new("B-TALLA", 2, 1, null), new("C-TALLA", 3, 1, null)], false, CancellationToken.None);
        int id = 10;
        foreach (var detalle in compra.Detalles)
        {
            detalle.Id = id++;
        }

        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() => compras.AprobarConDistribucionAsync(compra.Id,
            [new(11, [new(1, 2)]), new(12, [new(1, 2)])], CancellationToken.None));
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() => compras.AprobarConDistribucionAsync(compra.Id,
            [new(11, [new(1, 1), new(1, 1)]), new(12, [new(2, 3)])], CancellationToken.None));
        Assert.Equal(EstadoCompra.Pendiente, compra.Estado);
        Assert.Equal(10m, unidad.Productos.Elementos[0].CantidadActual);
        Assert.Empty(unidad.Auditoria.Elementos);

        await compras.AprobarConDistribucionAsync(compra.Id,
            [new(11, [new(1, 2)]), new(12, [new(1, 0), new(2, 3)])], CancellationToken.None);
        Assert.Equal(EstadoCompra.Aprobada, compra.Estado);
        Assert.Equal(12.5m, unidad.Productos.Elementos[0].CantidadActual);
        Assert.Equal(7m, unidad.Productos.Elementos[1].CantidadActual);
        Assert.Equal(8m, unidad.Productos.Elementos[2].CantidadActual);
        Assert.Equal(2, unidad.Auditoria.Elementos.Count);
    }

    [Theory]
    [InlineData(1, 1, 2, 2, 4)]
    [InlineData(null, 1, 2, 1, 4)]
    [InlineData(null, 1, 0, 2, 2)]
    [InlineData(null, 1, 2, 2, 5)]
    public async Task RechazaControlIncompatibleODistribucionInvalida(int? medida, int talla, int cantidad, int otraTalla, int total)
    {
        var (unidad, _, compras) = Crear();
        AltaEnCompra alta = new(1, "Guantes", TipoProducto.Consumible, null, null, null, 0, null, null,
            medida, [new(talla, cantidad), new(otraTalla, 2)]);
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            compras.RegistrarAsync(1, Fecha, [new(null, total, 2, alta)], true, CancellationToken.None));
        Assert.Empty(unidad.Productos.Elementos);
        Assert.Equal(1, unidad.Reversiones);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RechazarCompraDeConsumibleConservaSaldo(bool porTalla)
    {
        var (unidad, usuario, compras) = Crear();
        AltaEnCompra alta = new(1, "Limpiador", TipoProducto.Consumible, null, null, null, 0, null, null,
            porTalla ? null : 1, porTalla ? [new(2, 3)] : []);
        var registrada = await compras.RegistrarAsync(1, Fecha, [new(null, porTalla ? 3 : 3.5m, 2, alta)], true, CancellationToken.None);
        var codigo = Assert.Single(registrada.Detalles).CodigoBarras;
        var pendiente = await compras.RegistrarAsync(1, Fecha, [new(codigo, 4, 2, null)], false, CancellationToken.None);
        var aprobaciones = new AprobacionesService(unidad, usuario, TimeProvider.System);
        await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Compra, pendiente.Id, false, "Prueba");
        Assert.Equal(EstadoCompra.Rechazada, pendiente.Estado);
        Assert.Equal(porTalla ? 3 : 3.5m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
        Assert.DoesNotContain(unidad.Auditoria.Elementos, item => item.Accion == "COMPRA_REPOSICION_TALLA");
    }

    [Fact]
    public async Task NoReutilizaUnCodigoComercialQueFiguraEnUnaBaja()
    {
        var (unidad, _, compras) = Crear();
        unidad.Bajas.Sembrar(new() { CodigoBarrasSnapshot = "HIST-001" });
        AltaEnCompra alta = new(1, "Equipo", TipoProducto.Activo, null, null, null, 0, null, "HIST-001", null, []);
        var error = await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            compras.RegistrarAsync(1, Fecha, [new(null, 1, 2, alta)], true, CancellationToken.None));
        Assert.Equal("CodigoProveedor", error.Campo);
        Assert.Empty(unidad.Productos.Elementos);
        Assert.Equal(1, unidad.Reversiones);
    }

    [Fact]
    public async Task MezclarAltasConExistentesSeRechazaAntesDeRegistrar()
    {
        var (unidad, _, compras) = Crear();
        unidad.Productos.Sembrar(new() { CodigoBarras = "C1", CantidadActual = 3, Tipo = TipoProducto.Consumible });
        unidad.Productos.Unidades["C1"] = new() { Id = 1, Nombre = "Litro" };
        AltaEnCompra alta = new(1, "Equipo", TipoProducto.Activo, null, null, null, 0, null, null, null, []);
        var error = await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            compras.RegistrarAsync(1, Fecha, [new("C1", 2, 1, null), new(null, 1, 1, alta)], true, CancellationToken.None));
        Assert.Equal("Detalles", error.Campo);
        Assert.Empty(unidad.Compras.Elementos);
        Assert.Empty(unidad.Bloqueos);
        Assert.Equal(3m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
    }

    [Fact]
    public void AuditoriaDeTallasConservaSoloValoresNumericosPermitidos()
    {
        string json = """{"idTalla":2,"cantidadAdquirida":"valor textual","cantidadTalla":5,"password":"secreto"}""";
        using var minimizado = JsonDocument.Parse(ProteccionAuditoria.Minimizar(json)!);
        Assert.Equal(2, minimizado.RootElement.GetProperty("idTalla").GetInt32());
        Assert.Equal(5, minimizado.RootElement.GetProperty("cantidadTalla").GetInt32());
        Assert.False(minimizado.RootElement.TryGetProperty("cantidadAdquirida", out _));
        Assert.False(minimizado.RootElement.TryGetProperty("password", out _));
    }

    private static (UnidadDeTrabajoOperaciones, ContextoUsuarioPrueba, ComprasService) Crear()
    {
        var unidad = new UnidadDeTrabajoOperaciones();
        var usuario = new Usuario { Id = 1, Activo = true, Rol = RolUsuario.Admin, DebeCambiarPassword = false };
        unidad.Usuarios.Sembrar(usuario);
        unidad.Proveedores.Sembrar(new() { Id = 1, Nombre = "Proveedor" });
        unidad.Medidas.Sembrar(new() { Id = 1, Nombre = "Litro" });
        unidad.Tallas.Sembrar(new() { Id = 1, Nombre = "S" });
        unidad.Tallas.Sembrar(new() { Id = 2, Nombre = "M" });
        unidad.Tallas.Sembrar(new() { Id = 3, Nombre = "L" });
        unidad.CategoriasArea.Sembrar(new() { Id = 1, NombreArea = "Área", CodigoPrefijo = "AREA" });
        var contexto = new ContextoUsuarioPrueba(usuario);
        return (unidad, contexto, new(unidad, contexto, new(unidad), TimeProvider.System));
    }
}
