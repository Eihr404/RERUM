using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rerum.Application.Autenticacion;
using Rerum.Application.Configuration;
using Rerum.Application.Seguridad;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

public sealed class PrivilegiosAuditoriaTests : IClassFixture<BaseDatosFixture>
{
    private readonly BaseDatosFixture _fixture;

    public PrivilegiosAuditoriaTests(BaseDatosFixture fixture) => _fixture = fixture;

    [PruebaPostgresFact]
    public async Task EjecutorPuedeAuditarSinMutarRegistrosNiAsumirAlPropietario()
    {
        await using var configuracion = _fixture.CrearContexto();
        await using var conexion = (NpgsqlConnection)configuracion.Database.GetDbConnection();
        await conexion.OpenAsync();
        Assert.StartsWith("rerum_test_", conexion.Database, StringComparison.Ordinal);
        string rol = $"rerum_acl_{Guid.NewGuid():N}";
        string grupo = $"{rol}_grupo";
        using var identificadores = new NpgsqlCommandBuilder();
        string ejecutor = identificadores.QuoteIdentifier(rol);
        string heredado = identificadores.QuoteIdentifier(grupo);
        string propietario = identificadores.QuoteIdentifier(
            (string)(await EscalarAsync(conexion, "SELECT current_user::text"))!);
        string nucleo = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "privilegios_auditoria.sql"));
        bool creados = false;
        try
        {
            await using (var preparacion = await conexion.BeginTransactionAsync())
            {
                await EscalarAsync(conexion, $"""
                    CREATE ROLE {ejecutor} LOGIN;
                    CREATE ROLE {heredado} NOLOGIN;
                    GRANT {heredado} TO {ejecutor};
                    GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO {ejecutor};
                    GRANT USAGE ON ALL SEQUENCES IN SCHEMA public TO {ejecutor};
                    GRANT UPDATE (accion) ON public.auditoria TO PUBLIC, {ejecutor};
                    GRANT DELETE ON public.auditoria TO {heredado};
                    """);
                await FijarDestinoAsync(conexion, rol);
                await preparacion.SaveAsync("permiso_indirecto");
                await Assert.ThrowsAsync<PostgresException>(() => EscalarAsync(conexion, nucleo));
                await preparacion.RollbackAsync("permiso_indirecto");
                await EscalarAsync(conexion, $"REVOKE DELETE ON public.auditoria FROM {heredado}");
                await EscalarAsync(conexion, nucleo);
                await EscalarAsync(conexion, nucleo);
                await preparacion.CommitAsync();
                creados = true;
            }

            // La sesión de pruebas pasa a ser el login restringido, incluso a efectos de SET ROLE.
            await EscalarAsync(conexion, $"SET SESSION AUTHORIZATION {ejecutor}");
            Assert.Equal(rol, await EscalarAsync(conexion, "SELECT session_user::text"));
            Assert.Equal(false, await EscalarAsync(conexion,
                "SELECT has_any_column_privilege(current_user, 'public.auditoria', 'UPDATE')"));
            Assert.IsType<long>(await EscalarAsync(conexion,
                "INSERT INTO public.auditoria (accion, entidad) VALUES ('PRUEBA', 'privilegios') RETURNING id_auditoria"));
            Assert.Equal(1L, await EscalarAsync(conexion, "SELECT count(*) FROM public.auditoria WHERE entidad = 'privilegios'"));
            await DenegadoAsync("UPDATE public.auditoria SET accion = 'INVALIDO' WHERE false");
            await DenegadoAsync("DELETE FROM public.auditoria WHERE false");
            await DenegadoAsync("TRUNCATE public.auditoria");
            await DenegadoAsync("DELETE FROM public.administracion WHERE false");
            await DenegadoAsync($"ALTER TABLE public.auditoria OWNER TO {ejecutor}");
            await DenegadoAsync($"SET ROLE {propietario}");
            await EscalarAsync(conexion, $"SET ROLE {heredado}");
            await DenegadoAsync("UPDATE public.auditoria SET accion = 'INVALIDO' WHERE false");
            await EscalarAsync(conexion, "RESET ROLE");

            var opciones = new DbContextOptionsBuilder<RerumDbContext>().UseNpgsql(conexion)
                .AddInterceptors(new InterceptorAuditoria(new ContextoAuditoria())).Options;
            await using var contexto = new RerumDbContext(opciones);
            await using var unidad = new UnidadDeTrabajo(contexto);
            var passwords = new ServicioPassword();
            const string password = "SoloPruebas_2026!";
            var usuario = new Usuario
            {
                Cedula = "0102030405",
                Nombres = "Cuenta sintética",
                Telefono = "0999999999",
                Cargo = "Administrador",
                Rol = RolUsuario.Admin,
                Activo = true,
                Username = "acl.prueba",
                PasswordHash = passwords.Generar(password)
            };
            contexto.Usuarios.Add(usuario);
            await contexto.SaveChangesAsync();
            Assert.True(usuario.Id > 0);
            Assert.Single(await unidad.Auditoria.ListarPorEntidadAsync("administracion",
                usuario.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            var tokens = new GeneradorTokenSesion();
            var politica = new AuthOptions();
            var acceso = new ServicioAutenticacion(unidad, passwords, tokens, politica);
            var sesiones = new ServicioSesiones(unidad, tokens, politica);
            var login = await acceso.IniciarSesionAsync(new SolicitudLogin { Usuario = usuario.Username, Password = password });
            var sesion = await sesiones.ValidarTokenAsync(login.Token);
            Assert.NotNull(sesion);
            Assert.True(await sesiones.CerrarSesionAsync(sesion.Sesion.Id, usuario.Id));
            Assert.Null(await sesiones.ValidarTokenAsync(login.Token));
        }
        finally
        {
            if (creados)
            {
                await EscalarAsync(conexion, "RESET SESSION AUTHORIZATION");
                // Ambos roles son exclusivos del fixture y carecen de propiedad sobre objetos.
                await EscalarAsync(conexion, $"DROP OWNED BY {ejecutor}, {heredado}; DROP ROLE {ejecutor}, {heredado}");
            }
        }

        async Task DenegadoAsync(string sql)
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => EscalarAsync(conexion, sql));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        }
    }

    private static async Task FijarDestinoAsync(NpgsqlConnection conexion, string rol)
    {
        await using var comando = new NpgsqlCommand(
            "SELECT set_config('rerum.base_objetivo', current_database(), true), set_config('rerum.rol_ejecucion', @rol, true)", conexion);
        comando.Parameters.AddWithValue("rol", rol);
        await comando.ExecuteNonQueryAsync();
    }

    private static async Task<object?> EscalarAsync(NpgsqlConnection conexion, string sql)
    {
#pragma warning disable CA2100 // SQL fijo o nombres de roles efímeros delimitados por Npgsql.
        await using var comando = new NpgsqlCommand(sql, conexion);
#pragma warning restore CA2100
        return await comando.ExecuteScalarAsync();
    }
}
