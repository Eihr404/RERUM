using Rerum.Application.Aprobaciones;
using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Application.Movimientos;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Operaciones;

public sealed class MovimientosServiceTests
{
    [Theory]
    [InlineData(TipoMovimiento.Salida, 5)]
    public async Task SolicitudDelAsistenteAplicaSoloAlAprobar(TipoMovimiento tipo, int saldo)
    {
        var (unidad, identidad, servicio) = Crear(RolUsuario.Asistente);
        var movimiento = await servicio.RegistrarAsync(1, tipo, [new("M-1", 5, [])], null, CancellationToken.None);
        Assert.Equal(EstadoAprobacion.Pendiente, movimiento.EstadoAprobacion);
        Assert.Equal(10m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
        Assert.Empty(unidad.Auditoria.Elementos);

        identidad.Establecer(unidad.Usuarios.Elementos.Single(item => item.Rol == RolUsuario.Admin));
        var aprobaciones = new AprobacionesService(unidad, identidad, TimeProvider.System);
        await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Movimiento, movimiento.Id, true);
        Assert.Equal(saldo, Assert.Single(unidad.Productos.Elementos).CantidadActual);
        Assert.Equal(EstadoAprobacion.Aprobada, movimiento.EstadoAprobacion);
        Assert.Empty(unidad.Compras.Elementos);
        Assert.Equal(2, Assert.Single(unidad.Auditoria.Elementos).IdUsuario);
        await Assert.ThrowsAsync<ReglaNegocioException>(() => aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Movimiento, movimiento.Id, true));
        Assert.Equal(saldo, Assert.Single(unidad.Productos.Elementos).CantidadActual);
    }

    [Fact]
    public async Task AprobacionRevalidaSaldoYPermiteRechazarSinEfectos()
    {
        var (unidad, identidad, servicio) = Crear(RolUsuario.Asistente);
        var movimiento = await servicio.RegistrarAsync(1, TipoMovimiento.Salida, [new("M-1", 8, [])], null, CancellationToken.None);
        var producto = Assert.Single(unidad.Productos.Elementos);
        producto.RegistrarSalida(4);
        identidad.Establecer(unidad.Usuarios.Elementos.Single(item => item.Rol == RolUsuario.Admin));
        var aprobaciones = new AprobacionesService(unidad, identidad, TimeProvider.System);
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() => aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Movimiento, movimiento.Id, true));
        Assert.Equal(1, unidad.Reversiones);
        Assert.Equal(EstadoAprobacion.Pendiente, movimiento.EstadoAprobacion);
        await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Movimiento, movimiento.Id, false, "Stock insuficiente");
        Assert.Equal(EstadoAprobacion.Rechazada, movimiento.EstadoAprobacion);
        Assert.Equal(6m, producto.CantidadActual);
        Assert.Empty(unidad.Auditoria.Elementos);
    }

    [Fact]
    public async Task SalidaDirectaPorTallaConservaTotalYAudita()
    {
        var (unidad, _, servicio) = Crear(RolUsuario.Admin);
        unidad.Productos.Unidades.Remove("M-1");
        unidad.Productos.TallasProducto["M-1"] = [new(1, 3), new(2, 7)];
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            servicio.RegistrarAsync(1, TipoMovimiento.Salida, [new("M-1", 4, [new(1, 4)])], null, CancellationToken.None));
        var movimiento = await servicio.RegistrarAsync(1, TipoMovimiento.Salida, [new("M-1", 3, [new(1, 3)])], null, CancellationToken.None);
        Assert.Equal(EstadoAprobacion.Aprobada, movimiento.EstadoAprobacion);
        Assert.Equal(7m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
        Assert.Equal(7, Assert.Single(unidad.Productos.TallasProducto["M-1"]).Cantidad);
        var evento = Assert.Single(unidad.Auditoria.Elementos);
        Assert.Contains("\"idTrabajador\":1", evento.DatosDespues, StringComparison.Ordinal);
        Assert.Contains("\"cantidadTalla\":0", evento.DatosDespues, StringComparison.Ordinal);
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            servicio.RegistrarAsync(1, TipoMovimiento.Salida, [new("M-1", 7, [new(2, 7)])], null, CancellationToken.None));
    }

    [Fact]
    public async Task InconsistenciaPorTallaIdentificaProductoYDesfaseSinAplicarMovimiento()
    {
        var (unidad, _, servicio) = Crear(RolUsuario.Admin);
        unidad.Productos.Unidades.Remove("M-1");
        unidad.Productos.TallasProducto["M-1"] = [new(1, 5)];

        var error = await Assert.ThrowsAsync<ControlExistenciasCompraException>(() =>
            servicio.RegistrarAsync(1, TipoMovimiento.Salida,
                [new("M-1", 1, [new(1, 1)])], null, CancellationToken.None));

        Assert.Equal("control_existencias_inconsistente", error.Codigo);
        Assert.Contains("M-1", error.Message, StringComparison.Ordinal);
        Assert.Contains("diferencia: 5", error.Message, StringComparison.Ordinal);
        Assert.Empty(unidad.Movimientos.Elementos);
        Assert.Empty(unidad.Auditoria.Elementos);
        Assert.Equal(10m, unidad.Productos.Elementos.Single().CantidadActual);
    }

    [Theory]
    [InlineData(2, 1, "M-1")]
    [InlineData(35, 1, "M-1")]
    [InlineData(1, 1.5, "M-1")]
    [InlineData(1, 0, "M-1")]
    [InlineData(1, 1, "A-1")]
    [InlineData(1, 1, "B-1")]
    public async Task RegistroInvalidoNoGuarda(int trabajador, decimal cantidad, string codigo)
    {
        var (unidad, _, servicio) = Crear(RolUsuario.Admin);
        unidad.Productos.Sembrar(new() { CodigoBarras = "A-1", Tipo = TipoProducto.Activo, CantidadActual = 1 });
        unidad.Productos.Sembrar(new() { CodigoBarras = "B-1", Tipo = TipoProducto.Consumible, Estado = EstadoProducto.Baja });
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            servicio.RegistrarAsync(trabajador, TipoMovimiento.Salida, [new(codigo, cantidad, [])], null, CancellationToken.None));
        Assert.Empty(unidad.Movimientos.Elementos);
        Assert.Empty(unidad.Auditoria.Elementos);
    }

    [Fact]
    public async Task BloqueaSoloLecturaYSolicitudesPorTalla()
    {
        var (unidad, identidad, servicio) = Crear(RolUsuario.Asistente);
        identidad.Usuario!.SoloLectura = true;
        await Assert.ThrowsAsync<AccesoOperacionDenegadoException>(() =>
            servicio.RegistrarAsync(1, TipoMovimiento.Salida, [new("M-1", 1, [])], null, CancellationToken.None));
        identidad.Usuario.SoloLectura = false;
        unidad.Productos.Unidades.Remove("M-1");
        unidad.Productos.TallasProducto["M-1"] = [new(1, 10)];
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() =>
            servicio.RegistrarAsync(1, TipoMovimiento.Salida, [new("M-1", 1, [new(1, 1)])], null, CancellationToken.None));
        Assert.Empty(unidad.Movimientos.Elementos);
    }

    [Theory]
    [InlineData("../acta.pdf")]
    [InlineData("C:/acta.pdf")]
    [InlineData("archivo.exe")]
    [InlineData("sub/archivo.pdf:extra")]
    public async Task RechazaReferenciaInseguraAntesDeGuardar(string ruta)
    {
        var (unidad, _, servicio) = Crear(RolUsuario.Admin);
        var error = await Record.ExceptionAsync(() =>
            servicio.RegistrarAsync(1, TipoMovimiento.Salida, [new("M-1", 1, [])], ruta, CancellationToken.None));
        Assert.True(error is CampoCatalogoInvalidoException or ReglaNegocioException);
        Assert.Empty(unidad.Movimientos.Elementos);
    }

    [Fact]
    public async Task SalidaMixtaValidaTodosLosDetallesAntesDeModificarYConservaLasDosModalidades()
    {
        var (unidad, _, servicio) = Crear(RolUsuario.Admin);
        unidad.Productos.Sembrar(new() { CodigoBarras = "T-1", Tipo = TipoProducto.Consumible, CantidadActual = 5 });
        unidad.Productos.TallasProducto["T-1"] = [new(1, 2), new(2, 3)];
        await Assert.ThrowsAsync<CampoCatalogoInvalidoException>(() => servicio.RegistrarAsync(1, TipoMovimiento.Salida,
            [new("M-1", 2, []), new("T-1", 3, [new(1, 3)])], null, CancellationToken.None));
        Assert.Empty(unidad.Movimientos.Elementos);
        Assert.Empty(unidad.Auditoria.Elementos);
        Assert.Equal(10m, unidad.Productos.Elementos.Single(item => item.CodigoBarras == "M-1").CantidadActual);
        Assert.Equal(5m, unidad.Productos.Elementos.Single(item => item.CodigoBarras == "T-1").CantidadActual);
        Assert.Equal(1, unidad.Reversiones);

        var aplicado = await servicio.RegistrarAsync(1, TipoMovimiento.Salida,
            [new("M-1", 2, []), new("T-1", 1, [new(1, 1)])], null, CancellationToken.None);
        Assert.Equal(2, aplicado.Detalles.Count);
        Assert.Equal(8m, unidad.Productos.Elementos.Single(item => item.CodigoBarras == "M-1").CantidadActual);
        Assert.Equal(4m, unidad.Productos.Elementos.Single(item => item.CodigoBarras == "T-1").CantidadActual);
        Assert.Equal(4, unidad.Productos.TallasProducto["T-1"].Sum(talla => talla.Cantidad));
        Assert.Equal(2, unidad.Auditoria.Elementos.Count);
    }

    [Fact]
    public async Task FalloAntesDeConfirmarCompensaArchivoYRevierteUnidadDeTrabajo()
    {
        var (unidad, _, _) = Crear(RolUsuario.Admin);
        var actor = unidad.Usuarios.Elementos.Single(item => item.Rol == RolUsuario.Admin);
        var almacen = new AlmacenPrueba();
        var servicio = new MovimientosService(unidad, new ContextoUsuarioPrueba(actor), TimeProvider.System,
            new("", ""), new ComprobadorArchivosFalso(), almacen);
        unidad.FalloEnGuardado = 2;

        await Assert.ThrowsAsync<InvalidOperationException>(() => servicio.RegistrarAsync(1, TipoMovimiento.Salida,
            [new("M-1", 1, [])], null, CancellationToken.None, new("acta.pdf", "%PDF-"u8.ToArray())));
        Assert.Equal(1, unidad.Reversiones);
        Assert.Equal(0, unidad.Confirmaciones);
        Assert.True(almacen.Descartado);
    }

    private sealed class AlmacenPrueba : IAlmacenDocumental
    {
        public bool Descartado { get; private set; }

        public Task<ArchivoPreparado> PrepararAsync(ArchivoDocumental archivo, CancellationToken ct)
            => Task.FromResult(new ArchivoPreparado(archivo.Nombre, "adjuntos/evidencia.bin"));

        public Task<ArchivoDocumental> LeerAsync(string nombre, string ruta, CancellationToken ct)
            => throw new NotSupportedException();

        public void Descartar(ArchivoPreparado archivo) => Descartado = true;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AsistenteAutorizaSuSalidaYRegistraAuditoria(bool porTalla)
    {
        var (unidad, identidad, servicio) = Crear(RolUsuario.Asistente);
        if (porTalla)
        {
            unidad.Productos.Unidades.Remove("M-1");
            unidad.Productos.TallasProducto["M-1"] = [new(1, 4), new(2, 6)];
        }

        var salida = await servicio.RegistrarAsync(1, TipoMovimiento.Salida,
            [new("M-1", 2, porTalla ? [new(1, 2)] : [])], null, CancellationToken.None, autorizarAhora: true);
        Assert.Equal(EstadoAprobacion.Aprobada, salida.EstadoAprobacion);
        Assert.Equal(identidad.Usuario!.Id, salida.IdAutoriza);
        Assert.Equal(identidad.Usuario.Id, salida.IdAdmin);
        Assert.Equal(8m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
        Assert.Contains(unidad.Auditoria.Elementos, evento => evento.Accion == "MOVIMIENTO_AUTOAUTORIZADO");
        if (porTalla)
        {
            Assert.Equal(8, unidad.Productos.TallasProducto["M-1"].Sum(talla => talla.Cantidad));
        }
    }

    [Fact]
    public async Task ReposicionNuevaDesdeMovimientosSeRechazaSinCambiarExistencias()
    {
        var (unidad, identidad, servicio) = Crear(RolUsuario.Asistente);
        unidad.Productos.Unidades.Remove("M-1");
        unidad.Productos.TallasProducto["M-1"] = [new(1, 10)];
        unidad.Tallas.Sembrar(new() { Id = 2, Nombre = "M" });
        var conflicto = await Assert.ThrowsAsync<ConflictoOperacionException>(() => servicio.RegistrarAsync(1,
            TipoMovimiento.Reposicion, [new("M-1", 3, [])], null, CancellationToken.None, autorizarAhora: false));
        Assert.Equal("reposicion_movimientos_retirada", conflicto.Codigo);
        Assert.Contains("Compras", conflicto.Message, StringComparison.Ordinal);
        Assert.Equal(10m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
        Assert.Empty(unidad.Movimientos.Elementos);
        Assert.Empty(unidad.Auditoria.Elementos);
    }

    [Fact]
    public async Task AdministradorTampocoPuedeRegistrarReposicionDesdeMovimientos()
    {
        var (unidad, identidad, servicio) = Crear(RolUsuario.Admin);
        await Assert.ThrowsAsync<ConflictoOperacionException>(() => servicio.RegistrarAsync(1,
            TipoMovimiento.Reposicion, [new("M-1", 2, [])], null, CancellationToken.None, autorizarAhora: false));
        Assert.Equal(10m, Assert.Single(unidad.Productos.Elementos).CantidadActual);
        Assert.Empty(unidad.Movimientos.Elementos);
    }

    private static (UnidadDeTrabajoOperaciones, ContextoUsuarioPrueba, MovimientosService) Crear(RolUsuario rol)
    {
        var unidad = new UnidadDeTrabajoOperaciones();
        var admin = DatosOperaciones.Cuenta(2, RolUsuario.Admin);
        var asistente = DatosOperaciones.Cuenta(3, RolUsuario.Asistente);
        admin.DebeCambiarPassword = false;
        asistente.DebeCambiarPassword = false;
        unidad.Usuarios.Sembrar(admin);
        unidad.Usuarios.Sembrar(asistente);
        unidad.Trabajadores.Sembrar(new Trabajador { Id = 1, Activo = true });
        unidad.Trabajadores.Sembrar(new Trabajador { Id = 2, Activo = false });
        unidad.Productos.Sembrar(new() { CodigoBarras = "M-1", Tipo = TipoProducto.Consumible, CantidadActual = 10 });
        unidad.Productos.Unidades["M-1"] = new Medida { Id = 1, Nombre = "Unidad" };
        var identidad = new ContextoUsuarioPrueba(rol == RolUsuario.Admin ? admin : asistente);
        return (unidad, identidad, new(unidad, identidad, TimeProvider.System,
            new(Path.GetTempPath(), ""), new ComprobadorArchivosFalso()));
    }
}
