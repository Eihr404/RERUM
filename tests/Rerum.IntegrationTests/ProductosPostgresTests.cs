using Microsoft.EntityFrameworkCore;
using Rerum.Application.Operaciones;
using Rerum.Application.Productos;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

public sealed class ProductosPostgresTests(BaseDatosFixture fixture) : IClassFixture<BaseDatosFixture>
{
    [PruebaPostgresFact]
    public async Task ConsultaPaginadaPorCodigoAlternoYEdicionConservanStockYAuditan()
    {
        const string codigo = "HIST-01";
        int categoria;
        var ct = CancellationToken.None;
        await using (var contexto = fixture.CrearContexto())
        {
            var area = new CategoriaArea { NombreArea = "Área sintética", CodigoPrefijo = "NUEVO" };
            contexto.Set<CategoriaArea>().Add(area);
            await contexto.SaveChangesAsync(ct);
            categoria = area.Id;
            contexto.Set<Producto>().AddRange(
                new Producto { CodigoBarras = codigo, IdCategoria = categoria, Nombre = "Activo A", Tipo = TipoProducto.Activo, CantidadActual = 1 },
                new Producto { CodigoBarras = "HIST-02", IdCategoria = categoria, Nombre = "Consumible B", Tipo = TipoProducto.Consumible, CantidadActual = 15 });
            contexto.CodigosProveedorProducto.Add(new() { CodigoBarras = codigo, CodigoProveedor = "PROV-01" });
            await contexto.SaveChangesAsync(ct);
        }

        await using (var contexto = fixture.CrearContexto())
        {
            var servicio = new ProductosService(new UnidadDeTrabajo(contexto));
            var pagina = await servicio.BuscarAsync(null, categoria, null, EstadoProducto.Disponible, 2, 1, ct: ct);
            Assert.Equal(2, pagina.Total);
            Assert.False(Assert.Single(pagina.Elementos).EsActivo);
            var filtrado = await servicio.BuscarAsync("PROV-01", categoria, TipoProducto.Activo, null, 1, 20, ct: ct);
            Assert.Equal(codigo, Assert.Single(filtrado.Elementos).CodigoBarras);
            Assert.True((await servicio.DetalleAsync("PROV-01", ct)).Producto.EsActivo);
            await using var otroContexto = fixture.CrearContexto();
            await using var otraOperacion = new UnidadDeTrabajo(otroContexto);
            await otraOperacion.IniciarTransaccionAsync(ct);
            await otraOperacion.BloquearOperacionAsync("INVENTARIO_ACTIVOS", 1, ct);
            var activo = await otroContexto.Set<Producto>().SingleAsync(item => item.CodigoBarras == codigo, ct);
            activo.AjustarCantidad(0);
            await otraOperacion.GuardarCambiosAsync(ct);

            Task<DetalleProducto> edicion = servicio.EditarAsync(codigo, new(categoria, "Activo editado", null, null, null, 2, null), ct);
            await otraOperacion.ConfirmarTransaccionAsync(ct);
            var editado = await edicion.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Assert.Equal(codigo, editado.Producto.CodigoBarras);
            Assert.Equal(0m, editado.Producto.CantidadActual);
            Assert.Equal(EstadoProducto.Disponible, editado.Producto.Estado);
            Assert.Equal("PROV-01", Assert.Single(editado.CodigosProveedor));
        }

        await using var consulta = fixture.CrearContexto();
        Assert.True(await consulta.Auditorias.AnyAsync(item => item.Entidad == "producto"
            && item.IdEntidad == codigo && item.Accion == "ACTUALIZAR", ct));
    }
}
