using Rerum.Application.Aprobaciones;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Application.Prestamos;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Operaciones;

public sealed class PrestamosServiceTests
{
    private static readonly DateTimeOffset DiezDeLaManana = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);
    private static readonly string RaizDocumentos = Path.Combine(Path.GetTempPath(), "rerum-documentos-prueba");

    [Fact]
    public async Task AdministradorCreaPrestamoAprobadoYMarcaElActivoPrestado()
    {
        Escenario escenario = new();

        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));

        Assert.Equal("APROBADA", creado.EstadoAprobacion);
        Assert.Equal("PENDIENTE", creado.EstadoPrestamo);
        Assert.Equal(EstadoProducto.Prestado, escenario.Unidad.Productos.Elementos[0].Estado);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 22, 30, 0, TimeSpan.Zero), creado.FechaHoraLimite);
        Assert.Equal(1, escenario.Unidad.Confirmaciones);
        Assert.Contains("INVENTARIO_ACTIVOS:1", escenario.Unidad.Bloqueos);
    }

    [Fact]
    public async Task AsistenteCreaPrestamoPendienteSinReservarElActivo()
    {
        Escenario escenario = new();

        PrestamoResultado creado = await escenario.Servicio(escenario.Asistente).CrearAsync(Solicitud("SL1-ADM-0001"));

        Assert.Equal("PENDIENTE", creado.EstadoAprobacion);
        Assert.Null(creado.IdAutoriza);
        Assert.Equal(EstadoProducto.Disponible, escenario.Unidad.Productos.Elementos[0].Estado);
    }

    [Fact]
    public async Task PrestamoCreadoDespuesDe1730VenceA1730DelDiaSiguiente()
    {
        Escenario escenario = new();
        escenario.Reloj.Ahora = new DateTimeOffset(2026, 12, 7, 23, 0, 0, TimeSpan.Zero);

        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));

        Assert.Equal(new DateTimeOffset(2026, 12, 8, 22, 30, 0, TimeSpan.Zero), creado.FechaHoraLimite);
    }

    [Fact]
    public async Task CrearRespetaLaFechaHoraIndicada()
    {
        Escenario escenario = new();
        DateTimeOffset indicada = new(2026, 12, 9, 12, 0, 0, TimeSpan.FromHours(-5));

        PrestamoResultado creado = await escenario.Servicio().CrearAsync(
            new SolicitudPrestamo(1, indicada, ["SL1-ADM-0001"]));

        Assert.Equal(indicada.ToUniversalTime(), creado.FechaHoraLimite);
    }

    [Fact]
    public async Task CrearUsaLaHoraLimiteConfiguradaPorElPresidente()
    {
        Escenario escenario = new();
        escenario.Unidad.Configuracion.Sembrar(new Configuracion
        {
            Clave = ClavesConfiguracion.HoraLimitePrestamo,
            Valor = "16:00"
        });

        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));

        Assert.Equal(new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero), creado.FechaHoraLimite);
    }

    [Fact]
    public async Task CrearRechazaConsumibles()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Sembrar(DatosOperaciones.Consumible("LIM-0001"));

        await Assert.ThrowsAsync<ReglaNegocioException>(
            () => escenario.Servicio().CrearAsync(Solicitud("LIM-0001")));
        Assert.Equal(1, escenario.Unidad.Reversiones);
    }

    [Fact]
    public async Task CrearRechazaActivoYaPrestado()
    {
        Escenario escenario = new();
        escenario.Unidad.Productos.Elementos[0].Estado = EstadoProducto.Prestado;

        await Assert.ThrowsAsync<ReglaNegocioException>(
            () => escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001")));
    }

    [Fact]
    public async Task CrearRechazaTrabajadorInactivo()
    {
        Escenario escenario = new();
        escenario.Unidad.Trabajadores.Sembrar(DatosOperaciones.NuevoTrabajador(2, activo: false));

        await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio().CrearAsync(
            new SolicitudPrestamo(2, null, ["SL1-ADM-0001"])));
    }

    [Fact]
    public async Task CrearRechazaActivoRepetidoEnLaSolicitud()
    {
        Escenario escenario = new();

        await Assert.ThrowsAsync<ArgumentException>(() => escenario.Servicio().CrearAsync(
            new SolicitudPrestamo(1, null, ["SL1-ADM-0001", " sl1-adm-0001 "])));
    }

    [Fact]
    public async Task CuentaSoloLecturaNoPuedeCrearPrestamos()
    {
        Escenario escenario = new();
        Usuario consulta = DatosOperaciones.Cuenta(30, RolUsuario.Asistente, soloLectura: true);

        await Assert.ThrowsAsync<AccesoOperacionDenegadoException>(
            () => escenario.Servicio(consulta).CrearAsync(Solicitud("SL1-ADM-0001")));
    }

    [Fact]
    public async Task ElPrimerPrestamoAprobadoGanaYElSegundoSeRechazaAlAprobar()
    {
        Escenario escenario = new();
        PrestamosService asistente = escenario.Servicio(escenario.Asistente);
        PrestamoResultado primero = await asistente.CrearAsync(Solicitud("SL1-ADM-0001"));
        PrestamoResultado segundo = await asistente.CrearAsync(Solicitud("SL1-ADM-0001"));
        AprobacionesService aprobaciones = escenario.Aprobaciones();

        await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Prestamo, primero.Id, aprobar: true);

        await Assert.ThrowsAsync<ReglaNegocioException>(
            () => aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Prestamo, segundo.Id, aprobar: true));
        Assert.Equal(EstadoProducto.Prestado, escenario.Unidad.Productos.Elementos[0].Estado);
    }

    [Fact]
    public async Task RechazarPrestamoLoFinalizaSinTocarElActivo()
    {
        Escenario escenario = new();
        PrestamoResultado pendiente = await escenario.Servicio(escenario.Asistente).CrearAsync(Solicitud("SL1-ADM-0001"));

        await escenario.Aprobaciones().ResolverAsync(
            TipoSolicitudAprobacion.Prestamo, pendiente.Id, aprobar: false, motivoRechazo: "No corresponde");
        PrestamoResultado rechazado = await escenario.Servicio().ObtenerAsync(pendiente.Id);

        Assert.Equal("RECHAZADA", rechazado.EstadoAprobacion);
        Assert.Equal("FINALIZADO", rechazado.EstadoPrestamo);
        Assert.Equal(EstadoProducto.Disponible, escenario.Unidad.Productos.Elementos[0].Estado);
    }

    [Fact]
    public async Task DevolverRegistraLaFechaIndicadaYLiberaElActivo()
    {
        Escenario escenario = new();
        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));
        escenario.Reloj.Ahora = DiezDeLaManana.AddHours(10);
        DateTimeOffset devolucion = new(2026, 12, 7, 18, 45, 0, TimeSpan.FromHours(-5));

        PrestamoResultado devuelto = await escenario.Servicio().DevolverAsync(creado.Id, devolucion);

        Assert.Equal(devolucion.ToUniversalTime(), devuelto.FechaHoraDevolucion);
        Assert.Equal("FINALIZADO", devuelto.EstadoPrestamo);
        Assert.Equal(EstadoProducto.Disponible, escenario.Unidad.Productos.Elementos[0].Estado);
    }

    [Fact]
    public async Task DevolverRechazaFechaFutura()
    {
        Escenario escenario = new();
        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));

        await Assert.ThrowsAsync<ArgumentException>(
            () => escenario.Servicio().DevolverAsync(creado.Id, DiezDeLaManana.AddDays(1)));
    }

    [Fact]
    public async Task DevolverRechazaPrestamoPendienteDeAprobacion()
    {
        Escenario escenario = new();
        PrestamoResultado pendiente = await escenario.Servicio(escenario.Asistente).CrearAsync(Solicitud("SL1-ADM-0001"));

        await Assert.ThrowsAsync<ConflictoOperacionException>(
            () => escenario.Servicio().DevolverAsync(pendiente.Id, null));
    }

    [Fact]
    public async Task DevolverDosVecesSeRechaza()
    {
        Escenario escenario = new();
        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));
        await escenario.Servicio().DevolverAsync(creado.Id, null);

        await Assert.ThrowsAsync<ConflictoOperacionException>(
            () => escenario.Servicio().DevolverAsync(creado.Id, null));
    }

    [Fact]
    public async Task ListarMarcaAtrasadoCuandoPasaLaHoraLimite()
    {
        Escenario escenario = new();
        await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));
        escenario.Reloj.Ahora = new DateTimeOffset(2026, 12, 7, 23, 0, 0, TimeSpan.Zero);

        IReadOnlyList<PrestamoResultado> atrasados = await escenario.Servicio().ListarAsync(
            new FiltroPrestamos("atrasado", null, null, null, null, null, null));

        PrestamoResultado prestamo = Assert.Single(atrasados);
        Assert.True(prestamo.EstaAtrasado);
    }

    [Fact]
    public async Task ListarRechazaEstadoDesconocido()
    {
        Escenario escenario = new();

        await Assert.ThrowsAsync<ArgumentException>(() => escenario.Servicio().ListarAsync(
            new FiltroPrestamos("PERDIDO", null, null, null, null, null, null)));
    }

    [Fact]
    public async Task AgregarDocumentoRechazaRutaInexistente()
    {
        Escenario escenario = new();
        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));

        await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio().AgregarDocumentoAsync(
            creado.Id, new SolicitudDocumentoPrestamo("Acta", "actas/no-existe.pdf", null)));
    }

    [Fact]
    public async Task AgregarDocumentoRechazaRutaFueraDeLaCarpeta()
    {
        Escenario escenario = new();
        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));

        await Assert.ThrowsAsync<ReglaNegocioException>(() => escenario.Servicio().AgregarDocumentoAsync(
            creado.Id, new SolicitudDocumentoPrestamo("Acta", "../secreto.pdf", null)));
    }

    [Fact]
    public async Task VerificarDocumentosMarcaLosQueYaNoExisten()
    {
        Escenario escenario = new();
        PrestamoResultado creado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001"));
        string completa = Path.Combine(RaizDocumentos, "actas", "acta-1.pdf");
        escenario.Archivos.Agregar(completa);
        DocumentoResultado documento = await escenario.Servicio().AgregarDocumentoAsync(
            creado.Id, new SolicitudDocumentoPrestamo("Acta", "actas/acta-1.pdf", "Entrega"));
        escenario.Archivos.Existentes.Clear();

        IReadOnlyList<DocumentoResultado> verificados = await escenario.Servicio().VerificarDocumentosAsync(creado.Id);

        Assert.Equal("DISPONIBLE", documento.Estado);
        Assert.Equal("NO_ENCONTRADO", Assert.Single(verificados).Estado);
    }

    [Fact]
    public async Task SoloElPresidenteCambiaLaHoraLimite()
    {
        Escenario escenario = new();
        Usuario presidente = DatosOperaciones.Cuenta(40, RolUsuario.Admin, presidente: true);

        await Assert.ThrowsAsync<AccesoOperacionDenegadoException>(
            () => escenario.Servicio().CambiarHoraLimiteAsync("16:00"));
        string nueva = await escenario.Servicio(presidente).CambiarHoraLimiteAsync(" 16:15 ");

        Assert.Equal("16:15", nueva);
        Assert.Equal("16:15", await escenario.Servicio().ObtenerHoraLimiteAsync());
    }

    [Fact]
    public async Task CambiarHoraLimiteRechazaFormatoInvalido()
    {
        Escenario escenario = new();
        Usuario presidente = DatosOperaciones.Cuenta(40, RolUsuario.Admin, presidente: true);

        await Assert.ThrowsAsync<ArgumentException>(
            () => escenario.Servicio(presidente).CambiarHoraLimiteAsync("5 pm"));
    }

    [Fact]
    public async Task AsistenteAutoautorizaPrestamoConActorDeSesionYAuditoria()
    {
        Escenario escenario = new();
        var solicitud = Solicitud("SL1-ADM-0001") with { AutorizarAhora = true };
        var resultado = await escenario.Servicio(escenario.Asistente).CrearAsync(solicitud);
        Assert.Equal("APROBADA", resultado.EstadoAprobacion);
        Assert.Equal(escenario.Asistente.Id, resultado.IdAdmin);
        Assert.Equal(escenario.Asistente.Id, resultado.IdAutoriza);
        Assert.Equal(EstadoProducto.Prestado, Assert.Single(escenario.Unidad.Productos.Elementos).Estado);
        Assert.Equal("PRESTAMO_AUTOAUTORIZADO", Assert.Single(escenario.Unidad.Auditoria.Elementos).Accion);
    }

    [Fact]
    public async Task AsistenteNoPuedeAutoautorizarConSoloLectura()
    {
        Escenario escenario = new();
        escenario.Asistente.SoloLectura = true;
        var solicitud = Solicitud("SL1-ADM-0001") with { AutorizarAhora = true };
        await Assert.ThrowsAsync<AccesoOperacionDenegadoException>(() => escenario.Servicio(escenario.Asistente).CrearAsync(solicitud));
        Assert.Empty(escenario.Unidad.Prestamos.Elementos);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AprobacionConservaCabeceraYPersisteSoloLaDecision(bool administradorHistorico)
    {
        Escenario escenario = new();
        var creado = await escenario.Servicio(escenario.Asistente).CrearAsync(Solicitud("SL1-ADM-0001"));
        var pendiente = Assert.Single(escenario.Unidad.Prestamos.Elementos);
        if (administradorHistorico)
        {
            pendiente.IdAdmin = escenario.Administrador.Id;
        }

        int solicitante = pendiente.IdAdmin;
        await escenario.Aprobaciones().ResolverAsync(TipoSolicitudAprobacion.Prestamo, pendiente.Id, true);
        Assert.Equal(EstadoAprobacion.Aprobada, pendiente.EstadoAprobacion);
        Assert.Equal(solicitante, pendiente.IdAdmin);
        Assert.Equal(creado.FechaHoraSalida, pendiente.FechaHoraSalida);
        Assert.Equal(creado.FechaHoraLimite, pendiente.FechaHoraLimite);
        Assert.Equal(escenario.Administrador.Id, pendiente.IdAutoriza);
        Assert.Equal(EstadoProducto.Prestado, Assert.Single(escenario.Unidad.Productos.Elementos).Estado);
        Assert.Equal(0, escenario.Unidad.Prestamos.Actualizaciones);
        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            escenario.Aprobaciones().ResolverAsync(TipoSolicitudAprobacion.Prestamo, pendiente.Id, true));
    }

    [Fact]
    public async Task AdministradorNoPuedeRegistrarPendienteConUnaSolicitudManipulada()
    {
        Escenario escenario = new();
        var resultado = await escenario.Servicio().CrearAsync(Solicitud("SL1-ADM-0001") with { AutorizarAhora = false });
        Assert.Equal("APROBADA", resultado.EstadoAprobacion);
        Assert.Equal(escenario.Administrador.Id, resultado.IdAutoriza);
    }

    [Fact]
    public async Task FallaDePersistenciaDeLaDecisionSolicitaRollbackSinConfirmar()
    {
        Escenario escenario = new();
        var pendiente = await escenario.Servicio(escenario.Asistente).CrearAsync(Solicitud("SL1-ADM-0001"));
        int confirmaciones = escenario.Unidad.Confirmaciones;
        escenario.Unidad.FalloEnGuardado = escenario.Unidad.Guardados + 1;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            escenario.Aprobaciones().ResolverAsync(TipoSolicitudAprobacion.Prestamo, pendiente.Id, true));
        Assert.Equal(1, escenario.Unidad.Reversiones);
        Assert.Equal(confirmaciones, escenario.Unidad.Confirmaciones);
    }

    private static SolicitudPrestamo Solicitud(string codigo) => new(1, null, [codigo]);

    private sealed class Escenario
    {
        public Escenario()
        {
            Administrador.DebeCambiarPassword = false;
            Asistente.DebeCambiarPassword = false;
            Unidad.Usuarios.Sembrar(Administrador);
            Unidad.Usuarios.Sembrar(Asistente);
            Unidad.Trabajadores.Sembrar(DatosOperaciones.NuevoTrabajador(1));
            Unidad.Productos.Sembrar(DatosOperaciones.Activo("SL1-ADM-0001"));
        }

        public UnidadDeTrabajoOperaciones Unidad { get; } = new();

        public RelojPrueba Reloj { get; } = new(DiezDeLaManana);

        public ComprobadorArchivosFalso Archivos { get; } = new();

        public Usuario Administrador { get; } = DatosOperaciones.Cuenta(10, RolUsuario.Admin);

        public Usuario Asistente { get; } = DatosOperaciones.Cuenta(20, RolUsuario.Asistente);

        public PrestamosService Servicio(Usuario? usuario = null)
            => new(
                Unidad,
                new ContextoUsuarioPrueba(usuario ?? Administrador),
                Reloj,
                ZonaHorariaRerum.Desde("America/Guayaquil"),
                new PrestamosOptions(),
                new RutasServidor(RaizDocumentos, Path.GetTempPath()),
                Archivos);

        public AprobacionesService Aprobaciones()
            => new(Unidad, new ContextoUsuarioPrueba(Administrador), Reloj);
    }
}
