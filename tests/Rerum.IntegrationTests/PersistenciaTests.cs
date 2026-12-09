using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.ValueObjects;
using Rerum.Infrastructure.Persistence;

namespace Rerum.IntegrationTests;

public sealed class PersistenciaTests : IClassFixture<BaseDatosFixture>
{
    private readonly BaseDatosFixture _fixture;

    public PersistenciaTests(BaseDatosFixture fixture)
    {
        _fixture = fixture;
    }

    [PruebaPostgresFact]
    public async Task ScriptSqlCreaElEsquemaAprobado()
    {
        await using RerumDbContext contexto = _fixture.CrearContexto();

        Assert.Equal(
            27,
            await ContarAsync(
                contexto,
                "SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables " +
                "WHERE table_schema = 'public' AND table_type = 'BASE TABLE' " +
                "AND table_name <> '__EFMigrationsHistory'"));

        Assert.Equal(
            36,
            await ContarAsync(
                contexto,
                "SELECT COUNT(*)::int AS \"Value\" FROM pg_constraint " +
                "WHERE contype = 'c' AND connamespace = 'public'::regnamespace"));

        Assert.Equal(
            13,
            await ContarAsync(
                contexto,
                "SELECT COUNT(*)::int AS \"Value\" FROM pg_constraint " +
                "WHERE contype = 'u' AND connamespace = 'public'::regnamespace"));

        Assert.Equal(
            72,
            await ContarAsync(
                contexto,
                "SELECT COUNT(*)::int AS \"Value\" FROM pg_indexes " +
                "WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'"));

        Assert.Equal(
            1,
            await ContarAsync(
                contexto,
                "SELECT COUNT(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_producto_tipo'"));
    }

    [PruebaPostgresFact]
    public async Task EsquemaSqlCoincideConElMapeoDeTablasYColumnas()
    {
        await using var contexto = _fixture.CrearContexto();
        var modelo = contexto.Model.GetRelationalModel().Tables
            .SelectMany(tabla => tabla.Columns.Select(columna => $"{tabla.Name}.{columna.Name}"))
            .Order(StringComparer.Ordinal).ToArray();
        var instalada = await contexto.Database.SqlQueryRaw<string>("""
            SELECT table_name || '.' || column_name AS "Value"
            FROM information_schema.columns WHERE table_schema = 'public'
            """).ToListAsync();

        Assert.Equal(modelo, instalada.Order(StringComparer.Ordinal).ToArray());
    }

    [PruebaPostgresFact]
    public async Task RepositoriosGuardanYConsultarProductos()
    {
        await using RerumDbContext contexto = _fixture.CrearContexto();
        await using UnidadDeTrabajo unidad = new(contexto);

        string sufijo = NuevoSufijo();
        AreaProveedor area = new() { Nombre = $"Área proveedor {sufijo}" };
        CategoriaArea categoria = new()
        {
            NombreArea = $"Bodega {sufijo}",
            CodigoPrefijo = $"B{sufijo[..4]}"
        };

        await unidad.AreasProveedor.AgregarAsync(area);
        await unidad.CategoriasArea.AgregarAsync(categoria);
        await unidad.GuardarCambiosAsync();

        Assert.True(await unidad.AreasProveedor.Consultar().AnyAsync(item => item.Id == area.Id));
        Assert.True(await unidad.CategoriasArea.ExisteAsync(categoria.NombreArea, categoria.CodigoPrefijo));

        Producto producto = new()
        {
            CodigoBarras = $"CON-{sufijo}",
            IdCategoria = categoria.Id,
            Nombre = $"Producto {sufijo}",
            Tipo = TipoProducto.Consumible,
            CantidadActual = 5,
            StockMinimo = 2,
            FechaRegistro = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-5))
        };

        await unidad.Productos.AgregarAsync(producto);
        await unidad.GuardarCambiosAsync();

        Assert.True(await unidad.Productos.ExisteAsync(producto.CodigoBarras));

        (IReadOnlyList<Producto> elementos, int total) = await unidad.Productos.BuscarAsync(
            sufijo,
            categoria.Id,
            TipoProducto.Consumible,
            EstadoProducto.Disponible,
            pagina: 1,
            tamanoPagina: 10);

        Assert.Equal(1, total);
        Producto encontrado = Assert.Single(elementos);
        Assert.Equal(producto.CodigoBarras, encontrado.CodigoBarras);
        Assert.Equal(TipoProducto.Consumible, encontrado.Tipo);

        producto.AjustarCantidad(7);
        await unidad.GuardarCambiosAsync();

        Producto? recargado = await unidad.Productos.ObtenerPorIdAsync(producto.CodigoBarras);
        Assert.NotNull(recargado);
        Assert.Equal(7, recargado.CantidadActual);
        Assert.Equal(producto.FechaRegistro.ToUniversalTime(), recargado.FechaRegistro.ToUniversalTime());

        Assert.Equal("17:30", await unidad.Configuracion.ObtenerValorAsync("HORA_LIMITE_PRESTAMO"));
    }

    [PruebaPostgresFact]
    public async Task PrestamosAtrasadosYDocumentosSePersisten()
    {
        await using RerumDbContext contexto = _fixture.CrearContexto();
        string sufijo = NuevoSufijo();

        AreaTrabajo areaTrabajo = new() { Nombre = $"Oficina {sufijo}" };
        CategoriaArea categoria = new()
        {
            NombreArea = $"Bodega activos {sufijo}",
            CodigoPrefijo = $"A{sufijo[..4]}"
        };
        Usuario admin = CrearUsuario(sufijo);

        contexto.AddRange(areaTrabajo, categoria, admin);
        await contexto.SaveChangesAsync();

        Producto producto = new()
        {
            CodigoBarras = $"ACT-{sufijo}",
            IdCategoria = categoria.Id,
            Nombre = $"Activo {sufijo}",
            Tipo = TipoProducto.Activo,
            CantidadActual = 1,
            EstadoOperativo = EstadoOperativoProducto.Bueno
        };
        contexto.Productos.Add(producto);

        Trabajador trabajador = new()
        {
            IdAreaTrabajo = areaTrabajo.Id,
            Identificacion = $"T{sufijo}",
            Nombres = $"Trabajador {sufijo}",
            Contacto = "0999999999"
        };
        contexto.Trabajadores.Add(trabajador);

        await contexto.SaveChangesAsync();

        EstadoPrestamo estado = await contexto.EstadosPrestamo
            .SingleAsync(item => item.Codigo == EstadoPrestamoCodigo.Pendiente);

        DateTimeOffset ahora = DateTimeOffset.UtcNow;
        Prestamo prestamo = new()
        {
            IdTrabajador = trabajador.Id,
            IdAdmin = admin.Id,
            IdEstado = estado.Id,
            FechaHoraSalida = ahora.AddHours(-3),
            FechaHoraLimite = ahora.AddHours(-1),
            FechaHoraSolicitud = ahora.AddHours(-3)
        };
        prestamo.Detalles.Add(new DetallePrestamo
        {
            CodigoBarras = producto.CodigoBarras,
            Cantidad = 1
        });
        contexto.Prestamos.Add(prestamo);
        await contexto.SaveChangesAsync();

        await using UnidadDeTrabajo unidad = new(contexto);

        IReadOnlyList<Prestamo> atrasados = await unidad.Prestamos.ListarAtrasadosAsync(ahora);
        Assert.Contains(atrasados, item => item.Id == prestamo.Id);

        Prestamo? conDetalles = await unidad.Prestamos.ObtenerConDetallesAsync(prestamo.Id);
        Assert.NotNull(conDetalles);
        Assert.Single(conDetalles.Detalles);

        Documento documento = new()
        {
            IdPrestamo = prestamo.Id,
            NombreArchivo = "acta.pdf",
            Ruta = RutaDocumento.Crear("prestamos/acta.pdf"),
            IdAdmin = admin.Id
        };
        await unidad.Documentos.AgregarAsync(documento);
        await unidad.GuardarCambiosAsync();

        IReadOnlyList<Documento> documentos = await unidad.Documentos.ListarPorPrestamoAsync(prestamo.Id);
        Assert.Equal("prestamos/acta.pdf", Assert.Single(documentos).Ruta.Valor);
    }

    [PruebaPostgresFact]
    public async Task AuditoriaRegistraCambiosYOcultaPassword()
    {
        _fixture.ContextoAuditoria.IdUsuario = null;
        _fixture.ContextoAuditoria.DireccionIp = null;
        _fixture.ContextoAuditoria.Equipo = null;

        await using RerumDbContext contexto = _fixture.CrearContexto();
        string sufijo = NuevoSufijo();
        Usuario usuario = CrearUsuario(sufijo);

        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();

        _fixture.ContextoAuditoria.IdUsuario = usuario.Id;
        _fixture.ContextoAuditoria.DireccionIp = "127.0.0.1";
        _fixture.ContextoAuditoria.Equipo = "PC-PRUEBA";

        CategoriaArea categoria = new()
        {
            NombreArea = $"Bodega auditoría {sufijo}",
            CodigoPrefijo = $"U{sufijo[..4]}"
        };
        contexto.CategoriasArea.Add(categoria);
        await contexto.SaveChangesAsync();

        await using UnidadDeTrabajo unidad = new(contexto);
        IReadOnlyList<Auditoria> auditorias = await unidad.Auditoria.ListarPorEntidadAsync(
            "administracion",
            usuario.Id.ToString(CultureInfo.InvariantCulture));

        Auditoria creacion = Assert.Single(auditorias);
        Assert.Equal("CREAR", creacion.Accion);
        Assert.Null(creacion.IdUsuario);
        Assert.Null(creacion.DireccionIp);
        Assert.Null(creacion.Equipo);
        Assert.NotNull(creacion.DatosDespues);
        Assert.Contains("[OCULTO]", creacion.DatosDespues);
        Assert.DoesNotContain(usuario.PasswordHash, creacion.DatosDespues);

        IReadOnlyList<Auditoria> auditoriasCategoria = await unidad.Auditoria.ListarPorEntidadAsync(
            "categoria_area",
            categoria.Id.ToString(CultureInfo.InvariantCulture));

        Auditoria altaCategoria = Assert.Single(auditoriasCategoria);
        Assert.Equal("CREAR", altaCategoria.Accion);
        Assert.Equal(usuario.Id, altaCategoria.IdUsuario);
        Assert.Equal("127.0.0.1", altaCategoria.DireccionIp);
        Assert.Equal("PC-PRUEBA", altaCategoria.Equipo);
        Assert.Equal(categoria.Id.ToString(CultureInfo.InvariantCulture), altaCategoria.IdEntidad);

        usuario.DebeCambiarPassword = true;
        await contexto.SaveChangesAsync();
        var cambios = await unidad.Auditoria.ListarPorEntidadAsync("administracion", usuario.Id.ToString(CultureInfo.InvariantCulture));
        var actualizacion = Assert.Single(cambios, a => a.Accion == "ACTUALIZAR");
        Assert.Equal(usuario.Id, actualizacion.IdUsuario);
        Assert.Contains("\"DebeCambiarPassword\":false", actualizacion.DatosAntes);
        Assert.Contains("\"DebeCambiarPassword\":true", actualizacion.DatosDespues);
        Assert.Equal(2, cambios.Count);

        usuario.IntentosFallidos++;
        contexto.Auditorias.Add(new Auditoria
        {
            Accion = "LOGIN_FALLIDO",
            Entidad = "ADMINISTRACION",
            IdEntidad = usuario.Id.ToString(CultureInfo.InvariantCulture)
        });
        await contexto.SaveChangesAsync();
        Assert.Equal(2, (await unidad.Auditoria.ListarPorEntidadAsync(
            "administracion", usuario.Id.ToString(CultureInfo.InvariantCulture))).Count);
        Assert.Single(await unidad.Auditoria.ListarPorEntidadAsync(
            "ADMINISTRACION", usuario.Id.ToString(CultureInfo.InvariantCulture)));
    }

    [PruebaPostgresFact]
    public async Task FalloAlInsertarAuditoriaDeAltaRevierteLaEntidadGenerada()
    {
        string nombre = $"Bodega rollback {NuevoSufijo()}";
        _fixture.ContextoAuditoria.IdUsuario = int.MaxValue;
        try
        {
            await using var escritura = _fixture.CrearContexto();
            var categoria = new CategoriaArea { NombreArea = nombre, CodigoPrefijo = "RB1" };
            escritura.CategoriasArea.Add(categoria);
            await Assert.ThrowsAsync<DbUpdateException>(() => escritura.SaveChangesAsync());
            Assert.True(categoria.Id > 0);
            await using var lectura = _fixture.CrearContexto();
            Assert.False(await lectura.CategoriasArea.AnyAsync(c => c.NombreArea == nombre));
            string identificador = categoria.Id.ToString(CultureInfo.InvariantCulture);
            Assert.False(await lectura.Auditorias.AnyAsync(a => a.Entidad == "categoria_area" && a.IdEntidad == identificador));
        }
        finally
        {
            _fixture.ContextoAuditoria.IdUsuario = null;
        }
    }

    [PruebaPostgresFact]
    public async Task FalloDeAuditoriaEnUnidadDeTrabajoNoDejaUnaAltaParcial()
    {
        string nombre = $"Área transaccional {NuevoSufijo()}";
        _fixture.ContextoAuditoria.IdUsuario = int.MaxValue;
        try
        {
            await using var contexto = _fixture.CrearContexto();
            await using var unidad = new UnidadDeTrabajo(contexto);
            await unidad.IniciarTransaccionAsync();
            var area = new AreaProveedor { Nombre = nombre };
            await unidad.AreasProveedor.AgregarAsync(area);
            await Assert.ThrowsAsync<DbUpdateException>(() => unidad.GuardarCambiosAsync());
            await unidad.ConfirmarTransaccionAsync();
            await using var lectura = _fixture.CrearContexto();
            Assert.False(await lectura.AreasProveedor.AnyAsync(a => a.Nombre == nombre));
        }
        finally
        {
            _fixture.ContextoAuditoria.IdUsuario = null;
        }
    }

    [PruebaPostgresFact]
    public async Task CuentaAfectadaHistoricaNoSePresentaNiFiltraComoActor()
    {
        await using var contexto = _fixture.CrearContexto();
        var cuenta = CrearUsuario(NuevoSufijo());
        contexto.Usuarios.Add(cuenta);
        await contexto.SaveChangesAsync();
        var registro = new Auditoria
        {
            IdUsuario = cuenta.Id,
            IdEntidad = cuenta.Id.ToString(CultureInfo.InvariantCulture),
            Accion = "login_fallido",
            Entidad = "ADMINISTRACION"
        };
        contexto.Auditorias.Add(registro);
        await contexto.SaveChangesAsync();
        var repo = new Rerum.Infrastructure.Persistence.Repositorios.AuditoriaRepositorio(contexto);
        var detalle = await repo.ObtenerDetalleAsync(registro.Id, CancellationToken.None);
        Assert.NotNull(detalle);
        Assert.Null(detalle.Registro.Actor);
        Assert.Null(detalle.Registro.UsuarioActor);
        Assert.Equal(cuenta.Id, detalle.Registro.CuentaAfectada);
        Assert.Equal(cuenta.Username, detalle.Registro.UsuarioAfectado);
        var filtro = new Rerum.Application.Auditorias.FiltroAuditoria(
            null, null, cuenta.Id, "LOGIN_FALLIDO", "administracion", 1, 20);
        var (_, total) = await repo.ListarAsync(filtro, CancellationToken.None);
        Assert.Equal(0, total);
    }

    [PruebaPostgresFact]
    public async Task ConsultaAuditoriaPaginaYRedactaInstantaneasHistoricas()
    {
        await using var contexto = _fixture.CrearContexto();
        string entidad = $"prueba_{NuevoSufijo()}";
        DateTimeOffset fecha = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        var primero = new Auditoria
        {
            Entidad = entidad,
            Accion = "ACTUALIZAR",
            FechaHora = fecha,
            DatosAntes = """{"activo":true,"credencial":"sintetica"}""",
            DatosDespues = """{"activo":false,"nombre":"dato innecesario"}"""
        };
        var segundo = new Auditoria { Entidad = entidad, Accion = "ACTUALIZAR", FechaHora = fecha };
        var otro = new Auditoria { Entidad = entidad, Accion = "ACTUALIZAR_RECHAZADO", FechaHora = fecha };
        segundo.Entidad = entidad.ToUpperInvariant();
        segundo.Accion = "actualizar";
        contexto.Auditorias.AddRange(primero, segundo, otro);
        await contexto.SaveChangesAsync();

        var repo = new Rerum.Infrastructure.Persistence.Repositorios.AuditoriaRepositorio(contexto);
        var filtro = new Rerum.Application.Auditorias.FiltroAuditoria(fecha, fecha, null, " Actualizar ", entidad, 1, 1);
        var (pagina, total) = await repo.ListarAsync(filtro, CancellationToken.None);
        Assert.Equal(2, total);
        Assert.Equal(Math.Max(primero.Id, segundo.Id), Assert.Single(pagina).Id);
        var (siguiente, _) = await repo.ListarAsync(filtro with { Pagina = 2 }, CancellationToken.None);
        Assert.Equal(Math.Min(primero.Id, segundo.Id), Assert.Single(siguiente).Id);
        var detalle = await repo.ObtenerDetalleAsync(primero.Id, CancellationToken.None);
        Assert.NotNull(detalle);
        Assert.Contains("\"activo\":true", detalle.Antes);
        Assert.Contains("\"activo\":false", detalle.Despues);
        Assert.DoesNotContain("sintetica", detalle.Antes);
        Assert.DoesNotContain("dato innecesario", detalle.Despues);
        segundo.Accion = "CAMBIADO";
        await Assert.ThrowsAsync<InvalidOperationException>(() => contexto.SaveChangesAsync());
    }

    [PruebaPostgresFact]
    public async Task UnidadDeTrabajoRevierteUnaTransaccion()
    {
        await using RerumDbContext contexto = _fixture.CrearContexto();
        await using UnidadDeTrabajo unidad = new(contexto);
        string sufijo = NuevoSufijo();

        await unidad.AreasProveedor.AgregarAsync(new AreaProveedor { Nombre = $"Área {sufijo}" });
        await unidad.GuardarCambiosAsync();

        int antes = await unidad.AreasProveedor.Consultar().CountAsync();

        await unidad.IniciarTransaccionAsync();
        await unidad.AreasProveedor.AgregarAsync(new AreaProveedor { Nombre = $"Área temporal {sufijo}" });
        await unidad.GuardarCambiosAsync();
        await unidad.RevertirTransaccionAsync();

        await using RerumDbContext verificacion = _fixture.CrearContexto();
        int despues = await verificacion.AreasProveedor.CountAsync();

        Assert.Equal(antes, despues);
    }

    private static string NuevoSufijo()
        => Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..8].ToUpperInvariant();

    private static Usuario CrearUsuario(string sufijo) => new()
    {
        Cedula = $"C{sufijo}",
        Nombres = $"Usuario {sufijo}",
        Telefono = "0999999999",
        Cargo = "Administrador",
        Rol = RolUsuario.Admin,
        Username = $"usuario{sufijo}",
        PasswordHash = $"PBKDF2-SHA256:600000:sal-{sufijo}:hash-{sufijo}",
        Activo = true,
        DebeCambiarPassword = false
    };

    private static async Task<int> ContarAsync(RerumDbContext contexto, string consulta)
    {
        await contexto.Database.OpenConnectionAsync();

        try
        {
            await using var comando = contexto.Database.GetDbConnection().CreateCommand();
#pragma warning disable CA2100 // La consulta es una constante definida en esta misma prueba.
            comando.CommandText = consulta;
#pragma warning restore CA2100

            object? resultado = await comando.ExecuteScalarAsync();
            return Convert.ToInt32(resultado, CultureInfo.InvariantCulture);
        }
        finally
        {
            await contexto.Database.CloseConnectionAsync();
        }
    }
}

public sealed class PersistenciaRastreoTests
{
    [Fact]
    public async Task ActualizarProductoRastreadoSoloMarcaElSaldo()
    {
        var opciones = new DbContextOptionsBuilder<RerumDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=sin_conexion;Username=prueba").Options;
        await using var contexto = new RerumDbContext(opciones);
        await using var unidad = new UnidadDeTrabajo(contexto);
        var producto = new Producto { CodigoBarras = "RASTREO-1", Nombre = "Sintético", CantidadActual = 2 };
        contexto.Attach(producto);

        producto.CantidadActual = 1;
        unidad.Productos.Actualizar(producto);
        contexto.ChangeTracker.DetectChanges();

        Assert.Equal([nameof(Producto.CantidadActual)],
            contexto.Entry(producto).Properties.Where(propiedad => propiedad.IsModified)
                .Select(propiedad => propiedad.Metadata.Name).ToArray());
    }
}
