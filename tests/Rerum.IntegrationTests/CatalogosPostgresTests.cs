using Microsoft.EntityFrameworkCore;
using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

public sealed class CatalogosPostgresTests : IClassFixture<BaseDatosFixture>
{
    private readonly BaseDatosFixture _fixture;

    public CatalogosPostgresTests(BaseDatosFixture fixture) => _fixture = fixture;

    [PruebaPostgresFact]
    public async Task EditarCategoriaConProductosConservaLasReferenciasYLaAuditoria()
    {
        int id;
        CancellationToken ct = CancellationToken.None;
        await using (var contexto = _fixture.CrearContexto())
        {
            var servicio = CrearServicio(contexto);
            var categoria = await servicio.GuardarCategoriaAsync(null, "Bodega de prueba", "BP-A", ct);
            id = categoria.Id;
            contexto.Set<Producto>().Add(new Producto
            {
                CodigoBarras = "BP-A-1",
                IdCategoria = id,
                Nombre = "Producto de prueba",
                Tipo = TipoProducto.Consumible,
                CantidadActual = 5,
                StockMinimo = 2,
                FechaRegistro = DateTimeOffset.UtcNow
            });
            await contexto.SaveChangesAsync(ct);
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            var servicio = CrearServicio(contexto);
            var cambiada = await servicio.GuardarCategoriaAsync(id, "Bodega revisada", "BP-B", ct);
            Assert.Equal(id, cambiada.Id);
        }

        await using var verificacion = _fixture.CrearContexto();
        Assert.Equal(id, (await verificacion.Set<Producto>().SingleAsync(item => item.CodigoBarras == "BP-A-1", ct)).IdCategoria);
        Assert.Equal("BP-B", (await verificacion.Set<CategoriaArea>().SingleAsync(item => item.Id == id, ct)).CodigoPrefijo);
        Assert.True(await verificacion.Set<Auditoria>().AnyAsync(item =>
            item.Entidad == "categoria_area" && item.Accion == "ACTUALIZAR" && item.DatosDespues != null, ct));
    }

    [PruebaPostgresFact]
    public async Task AltasConcurrentesSoloCreanUnaMedida()
    {
        async Task<bool> CrearAsync()
        {
            await using var contexto = _fixture.CrearContexto();
            try
            {
                await CrearServicio(contexto).GuardarMedidaAsync(null, "Metro de prueba", CancellationToken.None);
                return true;
            }
            catch (ConflictoOperacionException)
            {
                return false;
            }
        }

        bool[] resultados = await Task.WhenAll(CrearAsync(), CrearAsync());

        Assert.Single(resultados, creado => creado);
        await using var verificacion = _fixture.CrearContexto();
        Assert.Equal(1, await verificacion.Set<Medida>().CountAsync(item => item.Nombre == "Metro de prueba"));
    }

    private CatalogosInventarioService CrearServicio(RerumDbContext contexto)
        => new(new UnidadDeTrabajo(contexto), _fixture.ContextoAuditoria, TimeProvider.System);
}
