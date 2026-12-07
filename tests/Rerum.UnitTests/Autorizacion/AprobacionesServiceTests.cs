using Rerum.Application.Abstractions;
using Rerum.Application.Aprobaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Autorizacion;

public sealed class AprobacionesServiceTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AprobarSolicitudPendienteGuardaActorYFechaEnUnaTransaccion()
    {
        Baja baja = CrearBajaPendiente();
        UnidadDeTrabajoFalsa unidad = new(baja);
        AprobacionesService servicio = CrearServicio(unidad, CrearUsuario(rol: RolUsuario.Admin));

        await servicio.ResolverAsync(TipoSolicitudAprobacion.Baja, baja.Id, aprobar: true);

        Assert.Equal(EstadoAprobacion.Aprobada, baja.EstadoAprobacion);
        Assert.Equal(22, baja.IdAutoriza);
        Assert.Equal(Ahora, baja.FechaHoraAutorizacion);
        Assert.Equal(1, unidad.Inicios);
        Assert.Equal(1, unidad.Bloqueos);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(1, unidad.Confirmaciones);
        Assert.Equal(0, unidad.Reversiones);
    }

    [Fact]
    public async Task SegundaAprobacionSecuencialNoAplicaElCambioDeNuevo()
    {
        Baja baja = CrearBajaPendiente();
        UnidadDeTrabajoFalsa unidad = new(baja);
        AprobacionesService servicio = CrearServicio(unidad, CrearUsuario(rol: RolUsuario.Admin));

        await servicio.ResolverAsync(TipoSolicitudAprobacion.Baja, baja.Id, aprobar: true);
        await Assert.ThrowsAsync<ReglaNegocioException>(
            () => servicio.ResolverAsync(TipoSolicitudAprobacion.Baja, baja.Id, aprobar: true));

        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(1, unidad.Confirmaciones);
        Assert.Equal(1, unidad.Reversiones);
    }

    [Fact]
    public async Task RechazoConservaMotivoNormalizado()
    {
        Baja baja = CrearBajaPendiente();
        UnidadDeTrabajoFalsa unidad = new(baja);
        AprobacionesService servicio = CrearServicio(unidad, CrearUsuario(rol: RolUsuario.Admin));

        await servicio.ResolverAsync(
            TipoSolicitudAprobacion.Baja,
            baja.Id,
            aprobar: false,
            motivoRechazo: "  Información incompleta  ");

        Assert.Equal(EstadoAprobacion.Rechazada, baja.EstadoAprobacion);
        Assert.Equal("Información incompleta", baja.MotivoRechazo);
        Assert.Equal(22, baja.IdAutoriza);
        Assert.Equal(Ahora, baja.FechaHoraAutorizacion);
    }

    [Fact]
    public async Task AsistenteNoPuedeAprobarNiIniciaTransaccion()
    {
        Baja baja = CrearBajaPendiente();
        UnidadDeTrabajoFalsa unidad = new(baja);
        AprobacionesService servicio = CrearServicio(unidad, CrearUsuario(rol: RolUsuario.Asistente));

        await Assert.ThrowsAsync<ReglaNegocioException>(
            () => servicio.ResolverAsync(TipoSolicitudAprobacion.Baja, baja.Id, aprobar: true));

        Assert.Equal(0, unidad.Inicios);
        Assert.Equal(EstadoAprobacion.Pendiente, baja.EstadoAprobacion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RechazoSinMotivoNoIniciaTransaccion(string? motivo)
    {
        Baja baja = CrearBajaPendiente();
        UnidadDeTrabajoFalsa unidad = new(baja);
        AprobacionesService servicio = CrearServicio(unidad, CrearUsuario(rol: RolUsuario.Admin));

        await Assert.ThrowsAsync<ArgumentException>(() => servicio.ResolverAsync(
            TipoSolicitudAprobacion.Baja,
            baja.Id,
            aprobar: false,
            motivoRechazo: motivo));

        Assert.Equal(0, unidad.Inicios);
        Assert.Equal(EstadoAprobacion.Pendiente, baja.EstadoAprobacion);
    }

    private static AprobacionesService CrearServicio(UnidadDeTrabajoFalsa unidad, Usuario usuario)
    {
        ContextoUsuarioFalso contexto = new(usuario);
        return new AprobacionesService(unidad, contexto, new RelojFijo(Ahora));
    }

    private static Baja CrearBajaPendiente() => new()
    {
        Id = 8,
        IdAdmin = 15,
        CodigoBarrasSnapshot = "ACTIVO-001",
        NombreProductoSnapshot = "Activo de prueba",
        Tipo = TipoBaja.Fisica,
        EstadoAprobacion = EstadoAprobacion.Pendiente
    };

    private static Usuario CrearUsuario(RolUsuario rol) => new()
    {
        Id = 22,
        Cedula = "0102030422",
        Nombres = "Usuario de prueba",
        Telefono = "0999999999",
        Cargo = rol == RolUsuario.Admin ? "Administrador" : "Asistente",
        Rol = rol,
        Username = "usuario.prueba",
        PasswordHash = "hash-de-prueba",
        Activo = true
    };

    private sealed class RelojFijo(DateTimeOffset fecha) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => fecha;
    }

    private sealed class ContextoUsuarioFalso(Usuario usuario) : IContextoUsuario
    {
        public Usuario? Usuario { get; } = usuario;

        public bool EstaAutenticado => Usuario is not null;

        public void Establecer(Usuario nuevaIdentidad)
            => throw new NotSupportedException();

        public void Limpiar()
            => throw new NotSupportedException();
    }

    private sealed class UnidadDeTrabajoFalsa(Baja baja) : IUnidadDeTrabajo
    {
        public int Inicios { get; private set; }

        public int Bloqueos { get; private set; }

        public int Guardados { get; private set; }

        public int Confirmaciones { get; private set; }

        public int Reversiones { get; private set; }

        public IUsuarioRepositorio Usuarios => throw new NotSupportedException();

        public ISesionRepositorio Sesiones => throw new NotSupportedException();

        public IConfiguracionRepositorio Configuracion => throw new NotSupportedException();

        public IProductoRepositorio Productos => throw new NotSupportedException();

        public ICategoriaAreaRepositorio CategoriasArea => throw new NotSupportedException();

        public IProveedorRepositorio Proveedores => throw new NotSupportedException();

        public ITrabajadorRepositorio Trabajadores => throw new NotSupportedException();

        public ICompraRepositorio Compras => throw new NotSupportedException();

        public IMovimientoRepositorio Movimientos => throw new NotSupportedException();

        public IPrestamoRepositorio Prestamos => throw new NotSupportedException();

        public IBajaRepositorio Bajas { get; } = new BajaRepositorioFalsa(baja);

        public IDocumentoRepositorio Documentos => throw new NotSupportedException();

        public IAuditoriaRepositorio Auditoria => throw new NotSupportedException();

        public IRespaldoRepositorio Respaldos => throw new NotSupportedException();

        public IImportacionRepositorio Importaciones => throw new NotSupportedException();

        public IMedidaRepositorio Medidas => throw new NotSupportedException();

        public ITallaRepositorio Tallas => throw new NotSupportedException();

        public IEstadoPrestamoRepositorio EstadosPrestamo => throw new NotSupportedException();

        public IAreaProveedorRepositorio AreasProveedor => throw new NotSupportedException();

        public IAreaTrabajoRepositorio AreasTrabajo => throw new NotSupportedException();

        public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }

        public Task IniciarTransaccionAsync(CancellationToken cancellationToken = default)
        {
            Inicios++;
            return Task.CompletedTask;
        }

        public Task BloquearAprobacionAsync(
            string tipo,
            int idSolicitud,
            CancellationToken cancellationToken = default)
        {
            Bloqueos++;
            Assert.Equal("BAJA", tipo);
            Assert.Equal(baja.Id, idSolicitud);
            return Task.CompletedTask;
        }

        public Task BloquearGestionUsuariosAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ConfirmarTransaccionAsync(CancellationToken cancellationToken = default)
        {
            Confirmaciones++;
            return Task.CompletedTask;
        }

        public Task RevertirTransaccionAsync(CancellationToken cancellationToken = default)
        {
            Reversiones++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class BajaRepositorioFalsa(Baja entidad) : IBajaRepositorio
    {
        public Task<Baja?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(id == entidad.Id ? entidad : null);

        public Task<IReadOnlyList<Baja>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Baja>>([entidad]);

        public Task AgregarAsync(Baja item, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void Actualizar(Baja item)
        {
        }

        public void Eliminar(Baja item)
        {
        }

        public IQueryable<Baja> Consultar() => new[] { entidad }.AsQueryable();

        public Task<IReadOnlyList<Baja>> ListarPendientesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Baja>>(
                entidad.EstadoAprobacion == EstadoAprobacion.Pendiente ? [entidad] : []);
    }
}
