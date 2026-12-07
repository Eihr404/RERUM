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
                AreaTrabajo area = new() { Nombre = "Área de prueba trabajadores" };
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
                contexto.AreasTrabajo.Add(area);
                contexto.Usuarios.Add(administrador);
                await contexto.SaveChangesAsync();
                idArea = area.Id;
            }

            fixture.ContextoAuditoria.IdUsuario = administrador.Id;
            TrabajadorDetalle creado;
            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == administrador.Id);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                TrabajadoresService servicio = new(new UnidadDeTrabajo(contexto), identidad);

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
                    creado.Identificacion,
                    creado.Nombres,
                    creado.Contacto,
                    false));
            }

            await using RerumDbContext consulta = fixture.CrearContexto();
            Trabajador persistido = await consulta.Trabajadores.SingleAsync(trabajador => trabajador.Id == creado.Id);
            Assert.Equal("AB-123", persistido.Identificacion);
            Assert.False(persistido.Activo);
            Assert.Single(await consulta.Trabajadores.ToListAsync());
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }
}
