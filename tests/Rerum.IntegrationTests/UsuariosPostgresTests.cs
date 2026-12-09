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
    public async Task TransferenciaPresidencialUsaPermisoPorColumnaYPersisteCambiosAuditoriaYSesion()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();
        try
        {
            var passwords = new ServicioPassword();
            const string password = "ClavePresidente2026!";
            int idPresidente;
            int idDestinatario;
            await using (RerumDbContext inicial = fixture.CrearContextoSemillas())
            {
                Usuario presidente = CrearAdministrador("presidente.f2", "0102030405");
                presidente.PasswordHash = passwords.Generar(password);
                Usuario destinatario = CrearAdministrador("destino.f2", "0102030406");
                destinatario.EsPresidente = false;
                inicial.Usuarios.AddRange(presidente, destinatario);
                await inicial.SaveChangesAsync();
                idPresidente = presidente.Id;
                idDestinatario = destinatario.Id;
                inicial.Sesiones.Add(new SesionUsuario
                {
                    IdUsuario = idPresidente,
                    TokenHash = "hash-sesion-transferencia-f2",
                    Estado = EstadoSesion.Activa
                });
                await inicial.SaveChangesAsync();
            }

            // Requisito preparado por PrivilegiosPruebas.sql; la prueba solo verifica, nunca concede permisos.
            Assert.True(await PrivilegioColumnaAsync(fixture, "es_presidente", "UPDATE"));
            Assert.True(await PrivilegioColumnaAsync(fixture, "rol_db", "UPDATE"));
            Assert.False(await PrivilegioColumnaAsync(fixture, "cedula", "UPDATE"));
            Assert.False(await PrivilegioColumnaAsync(fixture, "username", "UPDATE"));
            Assert.False(await PrivilegioColumnaAsync(fixture, "id_admin", "UPDATE"));
            Assert.True(await PrivilegioColumnaAsync(fixture, "password_hash", "UPDATE"));
            Assert.False(await PrivilegioTablaAsync(fixture, "administracion", "UPDATE"));
            Assert.False(await TieneMembresiasAsync(fixture));
            Assert.True(await ConcesionColumnaDirectaAsync(fixture, "es_presidente"));
            Assert.True(await ConcesionColumnaDirectaAsync(fixture, "rol_db"));
            Assert.False(await ConcesionColumnaDirectaAsync(fixture, "id_admin"));
            Assert.True(await ConcesionColumnaDirectaAsync(fixture, "password_hash"));
            Assert.False(await ExisteUpdatePublicoAsync(fixture));

            fixture.ContextoAuditoria.IdUsuario = idPresidente;
            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idPresidente);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                var servicio = new UsuariosAdministracionService(new UnidadDeTrabajo(contexto), identidad, passwords,
                    TimeProvider.System, new Rerum.Application.Configuration.AuthOptions(), fixture.ContextoAuditoria);

                UsuarioAdministrado transferido = await servicio.TransferirPresidenciaAsync(
                    new TransferenciaPresidencia(idDestinatario, password));
                Assert.Equal(idDestinatario, transferido.Id);
            }

            await using RerumDbContext verificacion = fixture.CrearContextoSemillas();
            Assert.False(await verificacion.Usuarios.Where(usuario => usuario.Id == idPresidente).Select(usuario => usuario.EsPresidente).SingleAsync());
            Assert.True(await verificacion.Usuarios.Where(usuario => usuario.Id == idDestinatario).Select(usuario => usuario.EsPresidente).SingleAsync());
            Assert.Equal(1, await verificacion.Usuarios.CountAsync(usuario => usuario.EsPresidente && usuario.Activo));
            Assert.Equal(EstadoSesion.Revocada, await verificacion.Sesiones.Where(sesion => sesion.IdUsuario == idPresidente)
                .Select(sesion => sesion.Estado).SingleAsync());
            Auditoria evento = await verificacion.Auditorias.SingleAsync(auditoria => auditoria.Accion == "PRESIDENCIA_TRANSFERIDA");
            Assert.Equal(idPresidente, evento.IdUsuario);
            Assert.Contains(idDestinatario.ToString(System.Globalization.CultureInfo.InvariantCulture), evento.DatosDespues);
            Assert.DoesNotContain(password, evento.DatosAntes + evento.DatosDespues, StringComparison.Ordinal);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [PruebaPostgresFact]
    public async Task AdministradorOrdinarioNoPuedeTransferirAunqueElRolSqlPuedaActualizarColumnaPresidencial()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();
        try
        {
            int idAdmin;
            int idPresidente;
            await using (RerumDbContext inicial = fixture.CrearContextoSemillas())
            {
                Usuario administrador = CrearAdministrador("admin.ordinario.f2", "0102030405");
                administrador.EsPresidente = false;
                Usuario presidente = CrearAdministrador("presidente.f2", "0102030406");
                inicial.Usuarios.AddRange(administrador, presidente);
                await inicial.SaveChangesAsync();
                idAdmin = administrador.Id;
                idPresidente = presidente.Id;
            }

            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idAdmin);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                var servicio = new UsuariosAdministracionService(new UnidadDeTrabajo(contexto), identidad,
                    new ServicioPassword(), TimeProvider.System);
                await Assert.ThrowsAsync<ReglaAdministracionUsuariosException>(() => servicio.TransferirPresidenciaAsync(
                    new TransferenciaPresidencia(idPresidente, "cualquier-password")));
            }

            await using RerumDbContext verificacion = fixture.CrearContextoSemillas();
            Assert.True(await verificacion.Usuarios.Where(usuario => usuario.Id == idPresidente).Select(usuario => usuario.EsPresidente).SingleAsync());
            Assert.False(await verificacion.Usuarios.Where(usuario => usuario.Id == idAdmin).Select(usuario => usuario.EsPresidente).SingleAsync());
            Assert.False(await verificacion.Auditorias.AnyAsync(auditoria => auditoria.Accion == "PRESIDENCIA_TRANSFERIDA"));
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [PruebaPostgresFact]
    public async Task DosTransferenciasConcurrentesConfirmanUnaSolaPresidencia()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();
        try
        {
            const string password = "ClavePresidente2026!";
            var passwords = new ServicioPassword();
            int idPresidente;
            int[] destinos;
            string cadena = fixture.CadenaConexionPrueba;
            await using (RerumDbContext inicial = fixture.CrearContextoSemillas())
            {
                Usuario presidente = CrearAdministrador("presidente.concurrente", "0102030405");
                presidente.PasswordHash = passwords.Generar(password);
                Usuario primero = CrearAdministrador("admin.destino1", "0102030406");
                primero.EsPresidente = false;
                Usuario segundo = CrearAdministrador("admin.destino2", "0102030407");
                segundo.EsPresidente = false;
                inicial.Usuarios.AddRange(presidente, primero, segundo);
                await inicial.SaveChangesAsync();
                idPresidente = presidente.Id;
                destinos = [primero.Id, segundo.Id];
            }

            async Task<bool> TransferirAsync(int destino)
            {
                var auditoria = new ContextoAuditoria { IdUsuario = idPresidente };
                var opciones = new DbContextOptionsBuilder<RerumDbContext>().UseNpgsql(cadena)
                    .AddInterceptors(new InterceptorAuditoria(auditoria)).Options;
                await using var contexto = new RerumDbContext(opciones);
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idPresidente);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                var servicio = new UsuariosAdministracionService(new UnidadDeTrabajo(contexto), identidad, passwords,
                    TimeProvider.System, new Rerum.Application.Configuration.AuthOptions(), auditoria);
                try
                {
                    await servicio.TransferirPresidenciaAsync(new TransferenciaPresidencia(destino, password));
                    return true;
                }
                catch (ReglaAdministracionUsuariosException)
                {
                    return false;
                }
            }

            bool[] resultados = await Task.WhenAll(destinos.Select(TransferirAsync));
            Assert.Single(resultados, transferida => transferida);
            await using RerumDbContext final = fixture.CrearContextoSemillas();
            Assert.Equal(1, await final.Usuarios.CountAsync(usuario => usuario.EsPresidente && usuario.Activo));
            Assert.Equal(1, await final.Auditorias.CountAsync(auditoria => auditoria.Accion == "PRESIDENCIA_TRANSFERIDA"));
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [PruebaPostgresFact]
    public async Task AdministradorSinPresidenteCreaAsistentePeroNoAdministrador()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();

        try
        {
            int idActor;
            await using (RerumDbContext inicial = fixture.CrearContextoSemillas())
            {
                Usuario administrador = CrearAdministrador();
                administrador.EsPresidente = false;
                inicial.Usuarios.Add(administrador);
                await inicial.SaveChangesAsync();
                idActor = administrador.Id;
            }

            fixture.ContextoAuditoria.IdUsuario = idActor;
            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idActor);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                UsuariosAdministracionService servicio = new(
                    new UnidadDeTrabajo(contexto), identidad, new ServicioPassword(), TimeProvider.System);

                UsuarioAdministrado creada = await servicio.CrearAsync(new CrearUsuario(
                    "0102030406", "Asistente ordinario", "0999999998", "Operacion", "r_asistente",
                    "asistente.ordinario", "ClaveTemporal2026!", false));

                Assert.False(creada.EsPresidente);
                Assert.Equal(RolUsuario.Asistente, creada.Rol);
                await Assert.ThrowsAsync<Rerum.Application.Operaciones.AccesoOperacionDenegadoException>(() => servicio.CrearAsync(
                    new CrearUsuario("0102030407", "Admin rechazado", "", "", "r_admin", "admin.rechazado", "ClaveTemporal2026!", false)));
            }

            await using RerumDbContext verificacion = fixture.CrearContextoSemillas();
            Usuario original = await verificacion.Usuarios.SingleAsync(usuario => usuario.Id == idActor);
            Usuario nuevo = await verificacion.Usuarios.SingleAsync(usuario => usuario.Username == "asistente.ordinario");
            Assert.False(original.EsPresidente);
            Assert.False(nuevo.EsPresidente);
            Assert.Equal(RolUsuario.Asistente, nuevo.Rol);
            Assert.Single(await verificacion.Usuarios.Where(usuario => usuario.Rol == RolUsuario.Admin && usuario.Activo).ToListAsync());
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [PruebaPostgresFact]
    public async Task CambioRolPresidencialRevocaSesionYPersisteRolYAuditoria()
    {
        BaseDatosFixture fixture = new();
        await fixture.InitializeAsync();
        try
        {
            const string password = "ClavePresidente2026!";
            var passwords = new ServicioPassword();
            int idPresidente;
            int idAsistente;
            await using (RerumDbContext inicial = fixture.CrearContextoSemillas())
            {
                Usuario presidente = CrearAdministrador("presidente.cambio.rol", "0102030405");
                presidente.PasswordHash = passwords.Generar(password);
                Usuario asistente = CrearAdministrador("asistente.cambio.rol", "0102030406");
                asistente.Rol = RolUsuario.Asistente;
                asistente.EsPresidente = false;
                asistente.DebeCambiarPassword = true;
                inicial.Usuarios.AddRange(presidente, asistente);
                await inicial.SaveChangesAsync();
                idPresidente = presidente.Id;
                idAsistente = asistente.Id;
                inicial.Sesiones.Add(new SesionUsuario
                {
                    IdUsuario = idAsistente,
                    TokenHash = "hash-sesion-cambio-rol-f2",
                    Estado = EstadoSesion.Activa
                });
                await inicial.SaveChangesAsync();
            }

            Assert.True(await PrivilegioColumnaAsync(fixture, "rol_db", "UPDATE"));
            Assert.False(await PrivilegioTablaAsync(fixture, "administracion", "UPDATE"));
            Assert.False(await PrivilegioColumnaAsync(fixture, "cedula", "UPDATE"));
            Assert.False(await PrivilegioColumnaAsync(fixture, "username", "UPDATE"));
            Assert.False(await PrivilegioColumnaAsync(fixture, "id_admin", "UPDATE"));
            Assert.True(await ConcesionColumnaDirectaAsync(fixture, "rol_db"));

            fixture.ContextoAuditoria.IdUsuario = idPresidente;
            await using (RerumDbContext contexto = fixture.CrearContexto())
            {
                Usuario actor = await contexto.Usuarios.SingleAsync(usuario => usuario.Id == idPresidente);
                ContextoUsuario identidad = new();
                identidad.Establecer(actor);
                var servicio = new UsuariosAdministracionService(new UnidadDeTrabajo(contexto), identidad, passwords,
                    TimeProvider.System, new Rerum.Application.Configuration.AuthOptions(), fixture.ContextoAuditoria);
                UsuarioAdministrado cambiada = await servicio.CambiarRolAsync(idAsistente,
                    new CambioRolUsuario("r_admin", false, password));
                Assert.Equal(RolUsuario.Admin, cambiada.Rol);
                Assert.True(cambiada.DebeCambiarPassword);
                UsuarioAdministrado degradada = await servicio.CambiarRolAsync(idAsistente,
                    new CambioRolUsuario("r_asistente", true, password));
                Assert.Equal(RolUsuario.Asistente, degradada.Rol);
                Assert.True(degradada.SoloLectura);
            }

            await using RerumDbContext verificacion = fixture.CrearContextoSemillas();
            Usuario persistida = await verificacion.Usuarios.SingleAsync(usuario => usuario.Id == idAsistente);
            Assert.Equal(RolUsuario.Asistente, persistida.Rol);
            Assert.True(persistida.SoloLectura);
            Assert.True(persistida.DebeCambiarPassword);
            Assert.Equal(EstadoSesion.Revocada, await verificacion.Sesiones.Where(sesion => sesion.IdUsuario == idAsistente)
                .Select(sesion => sesion.Estado).SingleAsync());
            List<Auditoria> eventos = await verificacion.Auditorias.Where(registro => registro.Accion == "ROL_USUARIO_CAMBIADO")
                .OrderBy(registro => registro.FechaHora).ToListAsync();
            Assert.Equal(2, eventos.Count);
            Assert.All(eventos, evento => Assert.Equal(idPresidente, evento.IdUsuario));
            Assert.Contains("r_asistente", eventos[0].DatosAntes);
            Assert.Contains("r_admin", eventos[0].DatosDespues);
            Assert.Contains("r_admin", eventos[1].DatosAntes);
            Assert.Contains("r_asistente", eventos[1].DatosDespues);
            Assert.DoesNotContain(password, string.Concat(eventos.Select(evento => evento.DatosAntes + evento.DatosDespues)), StringComparison.Ordinal);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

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

    private static async Task<bool> PrivilegioColumnaAsync(BaseDatosFixture fixture, string columna, string privilegio)
    {
        await using var conexion = new Npgsql.NpgsqlConnection(fixture.CadenaConexionPrueba);
        await conexion.OpenAsync();
        await using var comando = new Npgsql.NpgsqlCommand(
            "SELECT has_column_privilege(current_user, 'public.administracion', @columna, @privilegio)", conexion);
        comando.Parameters.AddWithValue("columna", columna);
        comando.Parameters.AddWithValue("privilegio", privilegio);
        return (bool)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<bool> PrivilegioTablaAsync(BaseDatosFixture fixture, string tabla, string privilegio)
    {
        await using var conexion = new Npgsql.NpgsqlConnection(fixture.CadenaConexionPrueba);
        await conexion.OpenAsync();
        await using var comando = new Npgsql.NpgsqlCommand(
            "SELECT has_table_privilege(current_user, @tabla, @privilegio)", conexion);
        comando.Parameters.AddWithValue("tabla", $"public.{tabla}");
        comando.Parameters.AddWithValue("privilegio", privilegio);
        return (bool)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<bool> ConcesionColumnaDirectaAsync(BaseDatosFixture fixture, string columna)
    {
        await using var conexion = new Npgsql.NpgsqlConnection(fixture.CadenaConexionPrueba);
        await conexion.OpenAsync();
        await using var comando = new Npgsql.NpgsqlCommand("""
            SELECT EXISTS (
                SELECT FROM pg_attribute atributo
                CROSS JOIN LATERAL aclexplode(atributo.attacl) permiso
                WHERE atributo.attrelid = 'public.administracion'::regclass
                  AND atributo.attname = @columna
                  AND permiso.grantee = (current_user::regrole)::oid
                  AND permiso.privilege_type = 'UPDATE')
            """, conexion);
        comando.Parameters.AddWithValue("columna", columna);
        return (bool)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<bool> ExisteUpdatePublicoAsync(BaseDatosFixture fixture)
    {
        await using var conexion = new Npgsql.NpgsqlConnection(fixture.CadenaConexionPrueba);
        await conexion.OpenAsync();
        await using var comando = new Npgsql.NpgsqlCommand("""
            SELECT EXISTS (
                SELECT FROM pg_class tabla
                CROSS JOIN LATERAL aclexplode(COALESCE(tabla.relacl, acldefault('r', tabla.relowner))) permiso
                WHERE tabla.oid = 'public.administracion'::regclass
                  AND permiso.grantee = 0 AND permiso.privilege_type = 'UPDATE')
                OR EXISTS (
                SELECT FROM pg_attribute atributo
                CROSS JOIN LATERAL aclexplode(atributo.attacl) permiso
                WHERE atributo.attrelid = 'public.administracion'::regclass
                  AND permiso.grantee = 0 AND permiso.privilege_type = 'UPDATE')
            """, conexion);
        return (bool)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<bool> TieneMembresiasAsync(BaseDatosFixture fixture)
    {
        await using var conexion = new Npgsql.NpgsqlConnection(fixture.CadenaConexionPrueba);
        await conexion.OpenAsync();
        await using var comando = new Npgsql.NpgsqlCommand(
            "SELECT EXISTS (SELECT FROM pg_auth_members WHERE member = (current_user::regrole)::oid)", conexion);
        return (bool)(await comando.ExecuteScalarAsync())!;
    }
}
