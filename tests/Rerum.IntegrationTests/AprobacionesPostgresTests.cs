using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Application.Aprobaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class AprobacionesPostgresTests
{
    [PruebaPostgresFact]
    public async Task ResolucionConcurrenteAplicaUnaSolaAprobacionYUnaSolaAuditoria()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();

        try
        {
            int idAdministrador;
            int idAsistente;
            int idBaja;
            Usuario aprobador;
            string cadenaConexion;

            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                cadenaConexion = contexto.Database.GetConnectionString()!;
                aprobador = CrearUsuario("admin.aprobador", RolUsuario.Admin);
                Usuario solicitante = CrearUsuario("asistente.solicitante", RolUsuario.Asistente);
                contexto.Usuarios.AddRange(aprobador, solicitante);
                await contexto.SaveChangesAsync();

                idAdministrador = aprobador.Id;
                idAsistente = solicitante.Id;

                Baja baja = new()
                {
                    IdAdmin = idAsistente,
                    CodigoBarrasSnapshot = "ACTIVO-PRUEBA-01",
                    NombreProductoSnapshot = "Activo de prueba",
                    Tipo = TipoBaja.Fisica,
                    EstadoAprobacion = EstadoAprobacion.Pendiente,
                    FechaHoraSolicitud = DateTimeOffset.UtcNow
                };
                contexto.Bajas.Add(baja);
                await contexto.SaveChangesAsync();
                idBaja = baja.Id;
            }

            fixture.ContextoAuditoria.IdUsuario = idAdministrador;

            async Task<bool> IntentarAprobarAsync()
            {
                DbContextOptions<RerumDbContext> opciones = new DbContextOptionsBuilder<RerumDbContext>()
                    .UseNpgsql(cadenaConexion)
                    .AddInterceptors(new InterceptorAuditoria(fixture.ContextoAuditoria))
                    .Options;
                await using RerumDbContext contexto = new(opciones);
                ContextoUsuario identidad = new();
                identidad.Establecer(aprobador);
                AprobacionesService servicio = new(
                    new UnidadDeTrabajo(contexto),
                    identidad,
                    TimeProvider.System);

                try
                {
                    await servicio.ResolverAsync(
                        TipoSolicitudAprobacion.Baja,
                        idBaja,
                        aprobar: true);
                    return true;
                }
                catch (ReglaNegocioException)
                {
                    return false;
                }
            }

            bool[] resultados = await Task.WhenAll(IntentarAprobarAsync(), IntentarAprobarAsync());

            Assert.Single(resultados, aprobado => aprobado);
            await using RerumDbContext consulta = fixture.CrearContexto();
            Baja persistida = await consulta.Bajas.SingleAsync(baja => baja.Id == idBaja);
            Assert.Equal(EstadoAprobacion.Aprobada, persistida.EstadoAprobacion);
            Assert.Equal(idAdministrador, persistida.IdAutoriza);

            List<Auditoria> auditorias = await consulta.Auditorias
                .Where(auditoria => auditoria.Entidad == "baja"
                    && auditoria.IdEntidad == idBaja.ToString(CultureInfo.InvariantCulture)
                    && auditoria.Accion == "ACTUALIZAR")
                .ToListAsync();
            Assert.Single(auditorias);
            Assert.Equal(idAdministrador, auditorias[0].IdUsuario);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    private static Usuario CrearUsuario(string username, RolUsuario rol) => new()
    {
        Cedula = rol == RolUsuario.Admin ? "0102030405" : "0102030406",
        Nombres = username,
        Telefono = "0999999999",
        Cargo = rol == RolUsuario.Admin ? "Administrador" : "Asistente",
        Rol = rol,
        Username = username,
        PasswordHash = "hash-para-fixture",
        Activo = true,
        DebeCambiarPassword = false
    };
}
