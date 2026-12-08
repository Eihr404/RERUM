using Rerum.Application.Bajas;
using Rerum.Application.Compras;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Operaciones;

public sealed class BajasServiceTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task BajaLogicaMarcaElProductoYConservaLaReferencia()
    {
        Escenario escenario = new();

        BajaResultado baja = await escenario.Servicio().CrearAsync(
            new SolicitudBaja(" sl1-adm-0001 ", "logica", "Daño", "Pantalla rota sin reparación"));

        Producto producto = escenario.Unidad.Productos.Elementos.Single();
        Assert.Equal("LOGICA", baja.Tipo);
        Assert.Equal("SL1-ADM-0001", baja.CodigoBarras);
        Assert.Equal("APROBADA", baja.EstadoAprobacion);
        Assert.Equal(EstadoProducto.Baja, producto.Estado);
        Assert.Equal(0, producto.CantidadActual);
        Assert.Equal(1, escenario.Unidad.Confirmaciones);
    }

    [Fact]
    public async Task BajaSinTipoSeRegistraComoLogica()
    {
        Escenario escenario = new();

        BajaResultado baja = await escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", null, "Obsolescencia", "Equipo sin soporte"));

        Assert.Equal("LOGICA", baja.Tipo);
    }

    [Fact]
    public async Task BajaDefinitivaDeConsumibleRetiraSaldosPorTallaYAuditaElDesglose()
    {
        Escenario escenario = new();
        Producto producto = Assert.Single(escenario.Unidad.Productos.Elementos);
        producto.Tipo = TipoProducto.Consumible;
        producto.CantidadActual = 5;
        escenario.Unidad.Productos.TallasProducto[producto.CodigoBarras] = [new CantidadPorTalla(1, 2), new(2, 3)];

        await escenario.Servicio().CrearAsync(new SolicitudBaja(producto.CodigoBarras, "LOGICA", "Daño", "Lote irrecuperable"));

        Assert.Equal(EstadoProducto.Baja, producto.Estado);
        Assert.Equal(0, producto.CantidadActual);
        Assert.Empty(escenario.Unidad.Productos.TallasProducto[producto.CodigoBarras]);
        Assert.Collection(escenario.Unidad.Auditoria.Elementos,
            fila => Assert.Contains("\"cantidadTalla\":2", fila.DatosAntes, StringComparison.Ordinal),
            fila => Assert.Contains("\"cantidadTalla\":3", fila.DatosAntes, StringComparison.Ordinal));
    }

    [Fact]
    public async Task BajaFisicaDentroDeLasHorasEliminaElProductoYGuardaSnapshot()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].FechaRegistro = Ahora.AddHours(-2);

        BajaResultado baja = await escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "FISICA", "Registro duplicado", "Se ingresó dos veces"));

        Assert.Equal("FISICA", baja.Tipo);
        Assert.Null(baja.CodigoBarras);
        Assert.Equal("SL1-ADM-0001", baja.CodigoBarrasSnapshot);
        Assert.Equal("Laptop", baja.NombreProductoSnapshot);
        Assert.Empty(escenario.Unidad.Productos.Elementos);
    }

    [Fact]
    public async Task BajaFisicaFueraDeLasHorasSeRechaza()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].FechaRegistro = Ahora.AddHours(-49);

        var conflicto = await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "FISICA", "Duplicado", "Se ingresó dos veces")));
        Assert.Equal("baja_fisica_no_permitida", conflicto.Codigo);
        Assert.Contains("48 horas", conflicto.Message, StringComparison.Ordinal);
        Assert.Single(escenario.Unidad.Productos.Elementos);
        Assert.Equal(1, escenario.Unidad.Reversiones);
    }

    [Fact]
    public async Task BajaFisicaConRelacionesSeRechaza()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].FechaRegistro = Ahora.AddHours(-1);
        escenario.Unidad.Productos.ConRelaciones.Add("SL1-ADM-0001");

        var conflicto = await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "FISICA", "Duplicado", "Se ingresó dos veces")));
        Assert.Contains("compra asociada", conflicto.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(escenario.Unidad.Productos.Elementos);
    }

    [Fact]
    public async Task BajaFisicaDesactivadaConCeroHoras()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].FechaRegistro = Ahora.AddMinutes(-5);
        escenario.Unidad.Configuracion.Sembrar(new Configuracion
        {
            Clave = ClavesConfiguracion.BajaFisicaHoras,
            Valor = "0"
        });

        await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "FISICA", "Duplicado", "Se ingresó dos veces")));
    }

    [Fact]
    public async Task AsistenteNoPuedeDarDeBaja()
    {
        Escenario escenario = new();
        Usuario asistente = DatosOperaciones.Cuenta(20, RolUsuario.Asistente);

        await Assert.ThrowsAsync<AccesoOperacionDenegadoException>(() => escenario.Servicio(asistente).CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "LOGICA", "Daño", "Pantalla rota")));
        Assert.Equal(EstadoProducto.Disponible, escenario.Unidad.Productos.Elementos[0].Estado);
    }

    [Fact]
    public async Task BajaDeActivoPrestadoCierraElPrestamoPorPerdida()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].Estado = EstadoProducto.Prestado;
        Prestamo prestamo = escenario.PrestamoAbierto("SL1-ADM-0001");

        await escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "LOGICA", "Pérdida", "El trabajador reportó la pérdida"));

        Assert.Equal(EstadosPrestamoMemoria.IdFinalizado, prestamo.IdEstado);
        Assert.Equal("Cerrado por pérdida", prestamo.MotivoRechazo);
        Assert.Null(prestamo.FechaHoraDevolucion);
        Assert.Equal(EstadoProducto.Baja, escenario.Unidad.Productos.Elementos[0].Estado);
    }

    [Fact]
    public async Task BajaDeActivoEnPrestamoMultipleSeRechaza()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].Estado = EstadoProducto.Prestado;
        escenario.PrestamoAbierto("SL1-ADM-0001", "SL1-ADM-0002");

        await Assert.ThrowsAsync<ReglaNegocioException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "LOGICA", "Pérdida", "Reportada")));
        Assert.Equal(EstadoProducto.Prestado, escenario.Unidad.Productos.Elementos[0].Estado);
    }

    [Fact]
    public async Task ProductoYaDadoDeBajaSeRechaza()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].Estado = EstadoProducto.Baja;

        await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "LOGICA", "Daño", "Otra vez")));
    }

    [Fact]
    public async Task ProductoInexistenteSeRechaza()
    {
        Escenario escenario = new();

        await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("NO-0001", "LOGICA", "Daño", "No existe")));
    }

    [Fact]
    public async Task MotivoYJustificacionSonObligatorios()
    {
        Escenario escenario = new();

        await Assert.ThrowsAsync<ArgumentException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "LOGICA", " ", "Justificación")));
        await Assert.ThrowsAsync<ArgumentException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "LOGICA", "Daño", null)));
    }

    [Fact]
    public async Task TipoDesconocidoSeRechaza()
    {
        Escenario escenario = new();

        await Assert.ThrowsAsync<ArgumentException>(() => escenario.Servicio().CrearAsync(
            new SolicitudBaja("SL1-ADM-0001", "TOTAL", "Daño", "Justificación")));
    }

    [Fact]
    public async Task ListarFiltraPorTipoYTexto()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Sembrar(DatosOperaciones.Activo("SL1-ADM-0002", "Proyector"));
        BajasService servicio = escenario.Servicio();
        await servicio.CrearAsync(new SolicitudBaja("SL1-ADM-0001", "LOGICA", "Daño", "Pantalla rota"));
        await servicio.CrearAsync(new SolicitudBaja("SL1-ADM-0002", "LOGICA", "Obsolescencia", "Sin repuestos"));

        IReadOnlyList<BajaResultado> resultado = await servicio.ListarAsync(
            new FiltroBajas("LOGICA", "proyector", null, null, null, null));

        Assert.Equal("SL1-ADM-0002", Assert.Single(resultado).CodigoBarrasSnapshot);
    }

    private sealed class Escenario
    {
        public Escenario()
        {
            Unidad.Usuarios.Sembrar(Administrador);
            Unidad.Productos.Sembrar(DatosOperaciones.Activo("SL1-ADM-0001"));
        }

        public UnidadDeTrabajoOperaciones Unidad { get; } = new();

        public Usuario Administrador { get; } = DatosOperaciones.Cuenta(10, RolUsuario.Admin);

        public BajasService Servicio(Usuario? usuario = null)
            => new(
                Unidad,
                new ContextoUsuarioPrueba(usuario ?? Administrador),
                new RelojPrueba(Ahora),
                ZonaHorariaRerum.Desde("America/Guayaquil"),
                new BajaFisicaOptions());

        public Prestamo PrestamoAbierto(params string[] codigos)
        {
            Prestamo prestamo = new()
            {
                Id = 1,
                IdTrabajador = 1,
                IdAdmin = Administrador.Id,
                IdEstado = EstadosPrestamoMemoria.IdPendiente,
                EstadoAprobacion = EstadoAprobacion.Aprobada,
                FechaHoraSalida = Ahora.AddHours(-3),
                FechaHoraLimite = Ahora.AddHours(4)
            };

            foreach (string codigo in codigos)
            {
                prestamo.Detalles.Add(new DetallePrestamo { IdPrestamo = 1, CodigoBarras = codigo, Cantidad = 1 });
            }

            Unidad.Prestamos.Sembrar(prestamo);
            return prestamo;
        }
    }
}
