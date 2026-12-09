using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Bajas;
using Rerum.Application.Configuration;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class BajasPorTallaPostgresTests(BaseDatosFixture fixture) : IClassFixture<BaseDatosFixture>
{
    [PruebaPostgresFact]
    public async Task BajaLogicaConRolOperativoConservaReferenciaYEliminaSaldosPorTalla()
    {
        const string codigo = "BAJ-0001";
        int idActor;
        await using (var datos = fixture.CrearContexto())
        {
            var cuenta = new Usuario
            {
                Cedula = "0102030405",
                Username = "admin.bajas.f2",
                Nombres = "Cuenta sintética",
                Telefono = "000",
                Cargo = "Pruebas",
                Rol = RolUsuario.Admin,
                Activo = true,
                DebeCambiarPassword = false,
                PasswordHash = "cuenta-no-autenticable"
            };
            var producto = new Producto
            {
                CodigoBarras = codigo,
                Categoria = new CategoriaArea { NombreArea = "Bajas sintéticas", CodigoPrefijo = "BAJ" },
                Nombre = "Guantes sintéticos",
                Tipo = TipoProducto.Consumible,
                CantidadActual = 5
            };
            var talla = new Talla { Nombre = "S" };
            datos.Usuarios.Add(cuenta);
            datos.Productos.Add(producto);
            datos.Set<Talla>().Add(talla);
            await datos.SaveChangesAsync();
            datos.TallasProducto.Add(new TallaProducto { CodigoBarras = codigo, IdTalla = talla.Id, CantidadTalla = 5 });
            await datos.SaveChangesAsync();
            idActor = cuenta.Id;
        }

        fixture.ContextoAuditoria.IdUsuario = idActor;
        await using (var contexto = fixture.CrearContexto())
        {
            await using var unidad = new UnidadDeTrabajo(contexto);
            var identidad = new ContextoUsuario();
            identidad.Establecer(await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idActor));
            var servicio = new BajasService(unidad, identidad, TimeProvider.System,
                ZonaHorariaRerum.Desde("America/Guayaquil"), new BajaFisicaOptions());
            await servicio.CrearAsync(new SolicitudBaja(codigo, "LOGICA", "Daño", "Lote irrecuperable"));
        }

        await using var lectura = fixture.CrearContexto();
        var persistido = await lectura.Productos.SingleAsync(producto => producto.CodigoBarras == codigo);
        Assert.Equal(EstadoProducto.Baja, persistido.Estado);
        Assert.Equal(0, persistido.CantidadActual);
        Assert.False(await lectura.TallasProducto.AnyAsync(talla => talla.CodigoBarras == codigo));
        Assert.Equal(codigo, (await lectura.Bajas.SingleAsync()).CodigoBarras);
        var evento = await lectura.Auditorias.SingleAsync(item => item.Accion == "BAJA_LOGICA_TALLAS");
        Assert.Equal(idActor, evento.IdUsuario);
        using var desglose = JsonDocument.Parse(evento.DatosAntes!);
        Assert.Equal(5, desglose.RootElement.GetProperty("cantidadTalla").GetInt32());
    }
}
