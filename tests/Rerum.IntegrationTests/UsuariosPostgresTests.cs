using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Application.Seguridad;
using Rerum.Application.Usuarios;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class UsuariosPostgresTests
{
    [PruebaPostgresFact]
    public async Task AltaDeCuentaPersisteHashYAuditoriaSinExponerLaPassword()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();

        try
        {
            int idAdministrador;
            await using (RerumDbContext inicial = fixture.CrearContexto())
            {
                Usuario administrador = CrearAdministrador();
                inicial.Usuarios.Add(administrador);
                await inicial.SaveChangesAsync();
                idAdministrador = administrador.Id;
            }

            fixture.ContextoAuditoria.IdUsuario = idAdministrador;
            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                Usuario administrador = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idAdministrador);
                ContextoUsuario identidad = new();
                identidad.Establecer(administrador);
                UsuariosAdministracionService servicio = new(
                    new UnidadDeTrabajo(contexto), identidad, new ServicioPassword(), TimeProvider.System);

                await servicio.CrearAsync(new CrearUsuario(
                    "0102030406", "Asistente de prueba", "0999999999", "Asistente", "r_asistente",
                    "asistente.prueba", "ClaveTemporal2026!", false));
            }

            await using RerumDbContext verificacion = fixture.CrearContexto();
            Usuario creada = await verificacion.Usuarios.SingleAsync(usuario => usuario.Username == "asistente.prueba");
            Assert.NotEqual("ClaveTemporal2026!", creada.PasswordHash);
            Assert.True(new ServicioPassword().Verificar("ClaveTemporal2026!", creada.PasswordHash).EsValida);
            Auditoria auditoria = await verificacion.Auditorias.SingleAsync(registro =>
                registro.Entidad == "administracion"
                && registro.IdEntidad == creada.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)
                && registro.Accion == "CREAR");
            Assert.Equal(idAdministrador, auditoria.IdUsuario);
            Assert.Contains("[OCULTO]", auditoria.DatosDespues, StringComparison.Ordinal);
            Assert.DoesNotContain("ClaveTemporal2026!", auditoria.DatosDespues, StringComparison.Ordinal);
            Assert.DoesNotContain("PBKDF2-SHA256", auditoria.DatosDespues, StringComparison.Ordinal);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [PruebaPostgresFact]
    public async Task MutacionesConcurrentesNoPuedenDesactivarAmbosAdministradores()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();

        try
        {
            int idPrimero;
            int idSegundo;
            string cadenaConexion;
            await using (RerumDbContext inicial = fixture.CrearContexto())
            {
                cadenaConexion = inicial.Database.GetConnectionString()!;
                Usuario primero = CrearAdministrador();
                Usuario segundo = CrearAdministrador("admin.segundo", "0102030406");
                segundo.EsPresidente = false;
                inicial.Usuarios.AddRange(primero, segundo);
                await inicial.SaveChangesAsync();
                idPrimero = primero.Id;
                idSegundo = segundo.Id;
            }

            async Task<bool> DesactivarAsync(int idObjetivo, int idActor)
            {
                ContextoAuditoria contextoAuditoria = new() { IdUsuario = idActor };
                DbContextOptions<RerumDbContext> opciones = new DbContextOptionsBuilder<RerumDbContext>()
                    .UseNpgsql(cadenaConexion)
                    .AddInterceptors(new InterceptorAuditoria(contextoAuditoria))
                    .Options;
                await using RerumDbContext contexto = new(opciones);
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idActor);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                UsuariosAdministracionService servicio = new(
                    new UnidadDeTrabajo(contexto), identidad, new ServicioPassword(), TimeProvider.System);

                try
                {
                    await servicio.ActualizarAsync(idObjetivo, new ActualizarUsuario(
                        "Administrador actualizado", "0999999999", "Administrador", false, false, null));
                    return true;
                }
                catch (ReglaAdministracionUsuariosException)
                {
                    return false;
                }
                catch (Rerum.Application.Operaciones.AccesoOperacionDenegadoException)
                {
                    return false;
                }
            }

            bool[] resultados = await Task.WhenAll(
                DesactivarAsync(idPrimero, idSegundo),
                DesactivarAsync(idSegundo, idPrimero));

            Assert.Single(resultados, resultado => resultado);
            await using RerumDbContext final = fixture.CrearContexto();
            Assert.Equal(1, await final.Usuarios.CountAsync(usuario => usuario.Rol == RolUsuario.Admin && usuario.Activo));
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [PruebaPostgresFact]
    public async Task LoginConcurrenteConRestablecimientoNoDejaActivaLaSesionAnterior()
    {
        var fixture = new BaseDatosFixture();
        await fixture.InitializeAsync();
        try
        {
            var passwords = new ServicioPassword();
            const string anterior = "ClaveAnterior2026!";
            const string temporal = "ClaveTemporal2026!";
            int idAdministrador;
            int idObjetivo;
            await using (var inicial = fixture.CrearContexto())
            {
                var administrador = CrearAdministrador();
                var objetivo = CrearAdministrador("asistente.carrera", "0102030406");
                objetivo.Rol = RolUsuario.Asistente;
                objetivo.EsPresidente = false;
                objetivo.PasswordHash = passwords.Generar(anterior);
                inicial.Usuarios.AddRange(administrador, objetivo);
                await inicial.SaveChangesAsync();
                idAdministrador = administrador.Id;
                idObjetivo = objetivo.Id;
            }

            async Task LoginAsync()
            {
                await using var contexto = fixture.CrearContexto();
                await using var unidad = new UnidadDeTrabajo(contexto);
                var autenticacion = new Rerum.Application.Autenticacion.ServicioAutenticacion(unidad, passwords,
                    new GeneradorTokenSesion(), new Rerum.Application.Configuration.AuthOptions());
                try
                {
                    await autenticacion.IniciarSesionAsync(new Rerum.Application.Autenticacion.SolicitudLogin
                    {
                        Usuario = "asistente.carrera",
                        Password = anterior
                    });
                }
                catch (Rerum.Application.Autenticacion.AutenticacionFallidaException)
                {
                    // El restablecimiento puede haber confirmado antes del intento.
                }
            }

            async Task RestablecerAsync()
            {
                await using var contexto = fixture.CrearContexto();
                await using var unidad = new UnidadDeTrabajo(contexto);
                var identidad = new ContextoUsuario();
                identidad.Establecer(await contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == idAdministrador));
                var usuarios = new UsuariosAdministracionService(unidad, identidad, passwords, TimeProvider.System);
                await usuarios.RestablecerPasswordAsync(idObjetivo, temporal);
            }

            await Task.WhenAll(LoginAsync(), RestablecerAsync());
            await using var final = fixture.CrearContexto();
            var cuenta = await final.Usuarios.SingleAsync(u => u.Id == idObjetivo);
            Assert.True(cuenta.DebeCambiarPassword);
            Assert.True(passwords.Verificar(temporal, cuenta.PasswordHash).EsValida);
            Assert.False(await final.Sesiones.AnyAsync(s => s.IdUsuario == idObjetivo && s.Estado == EstadoSesion.Activa));
            if (await final.Sesiones.AnyAsync(s => s.IdUsuario == idObjetivo))
            {
                Assert.True(await final.Auditorias.AnyAsync(a => a.Accion == "SESION_REVOCADA" && a.IdUsuario == idAdministrador));
            }
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    private static Usuario CrearAdministrador(
        string username = "admin.principal",
        string cedula = "0102030405") => new()
        {
            Cedula = cedula,
            Nombres = username,
            Telefono = "0999999999",
            Cargo = "Administrador",
            Rol = RolUsuario.Admin,
            Username = username,
            PasswordHash = "hash-fixture-seguro",
            Activo = true,
            DebeCambiarPassword = false,
            EsPresidente = true
        };
}
