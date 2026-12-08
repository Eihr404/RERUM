using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Application.Trabajadores;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class TrabajadoresPostgresTests
{
    [Fact]
    public void EFDetectaElNombreDeAreaYLaIdentificacionComoCamposEditables()
    {
        var opciones = new DbContextOptionsBuilder<RerumDbContext>()
            .UseNpgsql("Host=localhost;Port=1;Database=sin_conexion;Username=prueba").Options;
        using var contexto = new RerumDbContext(opciones);
        var area = new AreaTrabajo { Id = 1, Nombre = "Original" };
        var trabajador = new Trabajador { Id = 2, IdAreaTrabajo = 1, Identificacion = "AB-123" };
        contexto.Attach(area);
        contexto.Attach(trabajador);

        area.Nombre = "Actualizada";
        trabajador.Identificacion = "AB-456";
        contexto.ChangeTracker.DetectChanges();

        Assert.Equal(nameof(AreaTrabajo.Nombre),
            Assert.Single(contexto.Entry(area).Properties, propiedad => propiedad.IsModified).Metadata.Name);
        Assert.Equal(nameof(Trabajador.Identificacion),
            Assert.Single(contexto.Entry(trabajador).Properties, propiedad => propiedad.IsModified).Metadata.Name);
        Assert.Same(area, trabajador.AreaTrabajo);
    }

    [PruebaPostgresFact]
    public async Task CrudDeTrabajadorPersisteYAplicaUnicidadEnPostgres()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();

        try
        {
            int idArea;
            Usuario administrador;
            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                administrador = new Usuario
                {
                    Cedula = "0102030405",
                    Nombres = "Administradora de prueba",
                    Telefono = "0999999999",
                    Cargo = "Administradora",
                    Rol = RolUsuario.Admin,
                    Username = "admin.trabajadores.pg",
                    PasswordHash = "hash-de-prueba",
                    Activo = true,
                    DebeCambiarPassword = false,
                    EsPresidente = true
                };
                contexto.Usuarios.Add(administrador);
                await contexto.SaveChangesAsync();
            }

            fixture.ContextoAuditoria.IdUsuario = administrador.Id;
            TrabajadorDetalle creado;
            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == administrador.Id);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                TrabajadoresService servicio = new(new UnidadDeTrabajo(contexto), identidad);

                Assert.False(await contexto.Trabajadores.AnyAsync());
                idArea = (await servicio.CrearAreaAsync("Área de prueba trabajadores")).Id;
                var renombrada = await servicio.RenombrarAreaAsync(idArea, "Área renombrada de prueba");
                Assert.Equal("Área renombrada de prueba", renombrada.Nombre);
                int areaVacia = (await servicio.CrearAreaAsync("Área vacía de prueba")).Id;
                await servicio.EliminarAreaAsync(areaVacia);
                Assert.False(await contexto.AreasTrabajo.AnyAsync(area => area.Id == areaVacia));

                creado = await servicio.CrearAsync(new GuardarTrabajador(
                    idArea,
                    "  ab-123 ",
                    "Trabajador de prueba",
                    "0991234567",
                    true));

                await Assert.ThrowsAsync<TrabajadorDuplicadoException>(() => servicio.CrearAsync(new GuardarTrabajador(
                    idArea,
                    "AB-123",
                    "Otro trabajador",
                    "0991234568",
                    true)));

                await servicio.ActualizarAsync(creado.Id, new GuardarTrabajador(
                    idArea,
                    "ab-456",
                    creado.Nombres,
                    creado.Contacto,
                    false));
                await Assert.ThrowsAsync<ReglaTrabajadoresException>(() => servicio.EliminarAreaAsync(idArea));
            }

            await using RerumDbContext consulta = fixture.CrearContexto();
            Trabajador persistido = await consulta.Trabajadores.SingleAsync(trabajador => trabajador.Id == creado.Id);
            Assert.Equal("AB-456", persistido.Identificacion);
            Assert.Equal(idArea, persistido.IdAreaTrabajo);
            Assert.False(persistido.Activo);
            Assert.Single(await consulta.Trabajadores.ToListAsync());
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }
}
