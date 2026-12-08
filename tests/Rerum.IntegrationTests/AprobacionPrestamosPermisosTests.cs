using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rerum.Application.Aprobaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class AprobacionPrestamosPermisosTests
{
    [PrestamosProvisionadosFact]
    public async Task ResuelvePrestamosHistoricosConPermisosPorColumnaYUnaSolaAplicacion()
    {
        var conexion = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("RERUM_TEST_PRESTAMOS_CONNECTION")!);
        Assert.Equal("rerum_test_prestamos", conexion.Database);
        Assert.Equal("rerum_manual_app", conexion.Username);
        Assert.True(conexion.Host is "localhost" or "127.0.0.1" or "::1");
        int admin = LeerId("RERUM_TEST_PRESTAMOS_APROBADOR");
        await using (var sesion = new NpgsqlConnection(conexion.ConnectionString))
        {
            await sesion.OpenAsync();
            await using var permisos = new NpgsqlCommand("""
                SELECT current_user = 'rerum_manual_app'
                    AND NOT has_table_privilege('public.prestamo', 'UPDATE')
                    AND NOT has_column_privilege('public.prestamo', 'fecha_hora_salida', 'UPDATE')
                    AND NOT has_column_privilege('public.prestamo', 'fecha_hora_limite', 'UPDATE')
                    AND NOT has_column_privilege('public.prestamo', 'id_admin', 'UPDATE')
                """, sesion);
            Assert.True((bool)(await permisos.ExecuteScalarAsync())!);
        }

        await ComprobarAsync(LeerId("RERUM_TEST_PRESTAMO_ADMIN"), RolUsuario.Admin);
        await ComprobarAsync(LeerId("RERUM_TEST_PRESTAMO_ASISTENTE"), RolUsuario.Asistente);

        RerumDbContext CrearContexto()
        {
            var opciones = new DbContextOptionsBuilder<RerumDbContext>().UseNpgsql(conexion.ConnectionString)
                .AddInterceptors(new InterceptorAuditoria(new ContextoAuditoria { IdUsuario = admin })).Options;
            return new RerumDbContext(opciones);
        }

        async Task ComprobarAsync(int id, RolUsuario esperado)
        {
            await using var lectura = CrearContexto();
            var antes = await lectura.Set<Prestamo>().AsNoTracking().Include(item => item.Admin)
                .Include(item => item.Detalles).SingleAsync(item => item.Id == id);
            Assert.Equal(esperado, antes.Admin!.Rol);
            Assert.Equal(EstadoAprobacion.Pendiente, antes.EstadoAprobacion);
            var codigos = antes.Detalles.Select(item => item.CodigoBarras).ToArray();
            Assert.NotEmpty(codigos);

            async Task<bool> AprobarAsync()
            {
                await using var contexto = CrearContexto();
                await using var unidad = new UnidadDeTrabajo(contexto);
                var actor = new ContextoUsuario();
                actor.Establecer(await contexto.Usuarios.SingleAsync(item => item.Id == admin));
                try
                {
                    await new AprobacionesService(unidad, actor, TimeProvider.System)
                        .ResolverAsync(TipoSolicitudAprobacion.Prestamo, id, true);
                    return true;
                }
                catch (ReglaNegocioException)
                {
                    return false;
                }
            }

            Assert.Single(await Task.WhenAll(AprobarAsync(), AprobarAsync()), resultado => resultado);
            var despues = await lectura.Set<Prestamo>().AsNoTracking().SingleAsync(item => item.Id == id);
            Assert.Equal(EstadoAprobacion.Aprobada, despues.EstadoAprobacion);
            Assert.Equal(antes.IdAdmin, despues.IdAdmin);
            Assert.Equal(admin, despues.IdAutoriza);
            Assert.Equal(antes.FechaHoraSalida, despues.FechaHoraSalida);
            Assert.Equal(antes.FechaHoraLimite, despues.FechaHoraLimite);
            Assert.Equal(antes.IdEstado, despues.IdEstado);
            var productos = await lectura.Set<Producto>().AsNoTracking().Where(item => codigos.Contains(item.CodigoBarras)).ToListAsync();
            Assert.Equal(codigos.Length, productos.Count);
            Assert.All(productos, item => Assert.Equal(EstadoProducto.Prestado, item.Estado));
            var idTexto = id.ToString(CultureInfo.InvariantCulture);
            Assert.True(await lectura.Auditorias.AsNoTracking().AnyAsync(item =>
                item.Entidad == "prestamo" && item.IdEntidad == idTexto && item.IdUsuario == admin
                && item.FechaHora >= despues.FechaHoraAutorizacion));
        }
    }

    private static int LeerId(string variable)
        => int.Parse(Environment.GetEnvironmentVariable(variable)!, NumberStyles.None, CultureInfo.InvariantCulture);
}

internal sealed class PrestamosProvisionadosFactAttribute : FactAttribute
{
    public PrestamosProvisionadosFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RERUM_TEST_PRESTAMOS_CONNECTION")))
        {
            Skip = "Requiere la base aislada previamente aprovisionada y el rol operativo de préstamos.";
        }
    }
}
