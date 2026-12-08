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

public sealed class AprobacionPrestamosPermisosTests(BaseDatosFixture fixture) : IClassFixture<BaseDatosFixture>
{
    [PruebaPostgresFact]
    public async Task ResuelvePrestamosHistoricosConPermisosPorColumnaYUnaSolaAplicacion()
    {
        await using (var semillas = fixture.CrearContextoSemillas())
        {
            await semillas.Database.ExecuteSqlRawAsync("""
                INSERT INTO administracion (cedula,nombres_admin,telefono_admin,cargo,rol_db,username,password_hash)
                VALUES ('0102030401','Aprobador','000','Pruebas','r_admin','apr.prestamo','sintetico'),
                       ('0102030402','Solicitante','000','Pruebas','r_admin','sol.admin','sintetico'),
                       ('0102030403','Solicitante','000','Pruebas','r_asistente','sol.asistente','sintetico');
                INSERT INTO area_trabajo (area_trab_nombre) VALUES ('Área sintética');
                INSERT INTO trabajadores (id_area_trab, identificacion, trab_nombres, contacto)
                SELECT id_area_trab,'0102030404','Trabajador sintético','000' FROM area_trabajo;
                INSERT INTO categoria_area (nombre_area,codigo_prefijo) VALUES ('Activos de prueba','PR');
                INSERT INTO producto (codigo_barras,id_categoria,prod_nombre,tipo,cantidad_actual)
                SELECT codigo,id_categoria,'Activo de prueba',false,1
                FROM categoria_area CROSS JOIN (VALUES ('PR-001'),('PR-002')) AS activos(codigo);
                INSERT INTO prestamo (id_trabajador,id_admin,id_estado,fecha_hora_salida,fecha_hora_limite)
                SELECT id_trabajador,id_admin,id_estado,now(),now() + interval '1 day'
                FROM trabajadores CROSS JOIN administracion CROSS JOIN estado_prestamo
                WHERE username IN ('sol.admin','sol.asistente') AND es_pres_desc = 'PENDIENTE';
                INSERT INTO prest_d_produc (id_prestamo,codigo_barras,cantidad)
                SELECT p.id_prestamo, CASE WHEN a.username = 'sol.admin' THEN 'PR-001' ELSE 'PR-002' END, 1
                FROM prestamo p JOIN administracion a USING (id_admin);
                """);
        }

        await using var indices = fixture.CrearContexto();
        int admin = await indices.Usuarios.Where(cuenta => cuenta.Username == "apr.prestamo")
            .Select(cuenta => cuenta.Id).SingleAsync();
        var prestamos = await indices.Set<Prestamo>().Include(item => item.Admin)
            .ToDictionaryAsync(item => item.Admin!.Rol, item => item.Id);
        await using (var sesion = new NpgsqlConnection(fixture.CadenaConexionPrueba))
        {
            await sesion.OpenAsync();
            await using var permisos = new NpgsqlCommand("""
                SELECT NOT has_table_privilege('public.prestamo', 'UPDATE')
                    AND NOT has_column_privilege('public.prestamo', 'fecha_hora_salida', 'UPDATE')
                    AND NOT has_column_privilege('public.prestamo', 'fecha_hora_limite', 'UPDATE')
                    AND NOT has_column_privilege('public.prestamo', 'id_admin', 'UPDATE')
                """, sesion);
            Assert.True((bool)(await permisos.ExecuteScalarAsync())!);
        }

        await ComprobarAsync(prestamos[RolUsuario.Admin], RolUsuario.Admin);
        await ComprobarAsync(prestamos[RolUsuario.Asistente], RolUsuario.Asistente);

        RerumDbContext CrearContexto()
        {
            var opciones = new DbContextOptionsBuilder<RerumDbContext>().UseNpgsql(fixture.CadenaConexionPrueba)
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
}
