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
    public async Task ProteccionDeDespliegueRevocaPermisosPublicosYEsRepetible()
    {
        await using var conexion = new NpgsqlConnection(_fixture.CadenaMantenimientoPrueba);
        await conexion.OpenAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();
        await using var destino = new NpgsqlCommand("""
            SELECT set_config('rerum.base_objetivo', current_database(), true),
                   set_config('rerum.rol_ejecucion', @operador, true)
            """, conexion, transaccion);
        string operador = new NpgsqlConnectionStringBuilder(_fixture.CadenaConexionPrueba).Username!;
        destino.Parameters.AddWithValue("operador", operador);
        await destino.ExecuteNonQueryAsync();

        await EscalarAsync(conexion, "GRANT UPDATE (accion), DELETE ON public.auditoria TO PUBLIC");
        string proteccion = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "privilegios_auditoria.sql"));
        await EscalarAsync(conexion, proteccion);
        await EscalarAsync(conexion, proteccion);

        await using var verificar = new NpgsqlCommand("""
            SELECT NOT has_any_column_privilege(@operador, 'public.auditoria', 'UPDATE')
               AND NOT has_table_privilege(@operador, 'public.auditoria', 'DELETE')
            """, conexion, transaccion);
        verificar.Parameters.AddWithValue("operador", operador);
        Assert.Equal(true, await verificar.ExecuteScalarAsync());
        await transaccion.RollbackAsync();
    }

    [PruebaPostgresFact]
    public async Task EjecutorPuedeAuditarSinMutarRegistrosNiAsumirAlPropietario()
    {
        await using var configuracion = _fixture.CrearContexto();
        await using var conexion = (NpgsqlConnection)configuracion.Database.GetDbConnection();
        await conexion.OpenAsync();
        Assert.StartsWith("rerum_test_", conexion.Database, StringComparison.Ordinal);
        await using var preparacion = _fixture.CrearContextoSemillas();
        await preparacion.Database.OpenConnectionAsync();
        string propietario = (string)(await EscalarAsync(
            (NpgsqlConnection)preparacion.Database.GetDbConnection(), "SELECT current_user::text"))!;
        using var identificadores = new NpgsqlCommandBuilder();
        Assert.NotEqual(propietario, await EscalarAsync(conexion, "SELECT current_user::text"));
        Assert.Equal(false, await EscalarAsync(conexion,
            "SELECT has_any_column_privilege(current_user, 'public.auditoria', 'UPDATE')"));
        Assert.IsType<long>(await EscalarAsync(conexion,
            "INSERT INTO public.auditoria (accion, entidad) VALUES ('PRUEBA', 'privilegios') RETURNING id_auditoria"));
        Assert.Equal(1L, await EscalarAsync(conexion, "SELECT count(*) FROM public.auditoria WHERE entidad = 'privilegios'"));
        await DenegadoAsync("UPDATE public.auditoria SET accion = 'INVALIDO' WHERE false");
        await DenegadoAsync("DELETE FROM public.auditoria WHERE false");
        await DenegadoAsync("TRUNCATE public.auditoria");
        await DenegadoAsync("DELETE FROM public.administracion WHERE false");
        await DenegadoAsync("CREATE TABLE public.prueba_ddl (id int)");
        await DenegadoAsync($"SET ROLE {identificadores.QuoteIdentifier(propietario)}");

        var opciones = new DbContextOptionsBuilder<RerumDbContext>().UseNpgsql(conexion)
            .AddInterceptors(new InterceptorAuditoria(new ContextoAuditoria())).Options;
        await using var contexto = new RerumDbContext(opciones);
        await using var unidad = new UnidadDeTrabajo(contexto);
        var passwords = new ServicioPassword();
        string password = $"Prueba_{Guid.NewGuid():N}!";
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

        async Task DenegadoAsync(string sql)
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => EscalarAsync(conexion, sql));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        }
    }

    private static async Task<object?> EscalarAsync(NpgsqlConnection conexion, string sql)
    {
#pragma warning disable CA2100 // SQL fijo o nombres de roles efímeros delimitados por Npgsql.
        await using var comando = new NpgsqlCommand(sql, conexion);
#pragma warning restore CA2100
        return await comando.ExecuteScalarAsync();
    }
}
