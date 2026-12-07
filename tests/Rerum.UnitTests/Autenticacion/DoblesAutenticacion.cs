using Rerum.Application.Abstractions;
using Rerum.Application.Seguridad;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.UnitTests.Trabajadores;

namespace Rerum.UnitTests.Autenticacion;

internal sealed class UsuarioRepositorioFalso : IUsuarioRepositorio
{
    private readonly List<Usuario> _usuarios = [];

    public IReadOnlyList<Usuario> Elementos => _usuarios;

    public void Sembrar(Usuario usuario) => _usuarios.Add(usuario);

    public Task<Usuario?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.FirstOrDefault(usuario => usuario.Id == id));

    public Task<IReadOnlyList<Usuario>> ListarAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Usuario>>(_usuarios);

    public Task AgregarAsync(Usuario entidad, CancellationToken cancellationToken = default)
    {
        _usuarios.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(Usuario entidad)
    {
    }

    public void Eliminar(Usuario entidad) => _usuarios.Remove(entidad);

    public IQueryable<Usuario> Consultar() => _usuarios.AsQueryable();

    public Task<Usuario?> ObtenerPorNombreUsuarioAsync(
        string nombreUsuario,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.FirstOrDefault(usuario => usuario.Username == nombreUsuario));

    public Task<bool> ExisteNombreUsuarioAsync(
        string nombreUsuario,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.Any(usuario => usuario.Username == nombreUsuario));

    public Task<Usuario?> ObtenerPresidenteAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.FirstOrDefault(usuario => usuario.EsPresidente));
}

internal sealed class SesionRepositorioFalso : ISesionRepositorio
{
    private readonly List<SesionUsuario> _sesiones = [];

    public IReadOnlyList<SesionUsuario> Elementos => _sesiones;

    public void Sembrar(SesionUsuario sesion) => _sesiones.Add(sesion);

    public Task<SesionUsuario?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_sesiones.FirstOrDefault(sesion => sesion.Id == id));

    public Task<IReadOnlyList<SesionUsuario>> ListarAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SesionUsuario>>(_sesiones);

    public Task AgregarAsync(SesionUsuario entidad, CancellationToken cancellationToken = default)
    {
        _sesiones.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(SesionUsuario entidad)
    {
    }

    public void Eliminar(SesionUsuario entidad) => _sesiones.Remove(entidad);

    public IQueryable<SesionUsuario> Consultar() => _sesiones.AsQueryable();

    public Task<SesionUsuario?> ObtenerActivaPorUsuarioAsync(
        int idUsuario,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_sesiones.FirstOrDefault(
            sesion => sesion.IdUsuario == idUsuario && sesion.Estado == EstadoSesion.Activa));

    public Task<SesionUsuario?> ObtenerPorTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_sesiones.FirstOrDefault(sesion => sesion.TokenHash == tokenHash));

    public async Task<bool> RegistrarActividadActivaAsync(Guid id, DateTimeOffset ahora,
        DateTimeOffset limiteAbsoluto, DateTimeOffset limiteInactividad, CancellationToken cancellationToken = default)
    {
        var sesion = await ObtenerPorIdAsync(id, cancellationToken);
        if (sesion is not { EstaActiva: true } || sesion.FechaInicio <= limiteAbsoluto
            || sesion.UltimaActividad <= limiteInactividad)
        {
            return false;
        }

        if (sesion.UltimaActividad < ahora)
        {
            sesion.RegistrarActividad(ahora);
        }

        return true;
    }

    public async Task<bool> CerrarActivaAsync(Guid id, int idUsuario, DateTimeOffset ahora,
        CancellationToken cancellationToken = default)
    {
        var sesion = await ObtenerPorIdAsync(id, cancellationToken);
        if (sesion is not { EstaActiva: true } || sesion.IdUsuario != idUsuario)
        {
            return false;
        }

        sesion.Cerrar(ahora);
        return true;
    }

    public Task<int> RevocarActivasAsync(
        int idUsuario,
        DateTimeOffset fecha,
        CancellationToken cancellationToken = default)
    {
        List<SesionUsuario> activas = _sesiones
            .Where(sesion => sesion.IdUsuario == idUsuario && sesion.Estado == EstadoSesion.Activa)
            .ToList();

        foreach (SesionUsuario sesion in activas)
        {
            sesion.Cerrar(fecha, revocada: true);
        }

        return Task.FromResult(activas.Count);
    }
}

internal sealed class AuditoriaRepositorioFalso : IAuditoriaRepositorio
{
    private readonly List<Auditoria> _registros = [];

    public IReadOnlyList<Auditoria> Elementos => _registros;

    public Task<Auditoria?> ObtenerPorIdAsync(long id, CancellationToken cancellationToken = default)
        => Task.FromResult(_registros.FirstOrDefault(registro => registro.Id == id));

    public Task<IReadOnlyList<Auditoria>> ListarAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Auditoria>>(_registros);

    public Task AgregarAsync(Auditoria entidad, CancellationToken cancellationToken = default)
    {
        _registros.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(Auditoria entidad)
    {
    }

    public void Eliminar(Auditoria entidad) => _registros.Remove(entidad);

    public IQueryable<Auditoria> Consultar() => _registros.AsQueryable();

    public Task<IReadOnlyList<Auditoria>> ListarPorEntidadAsync(
        string entidad,
        string idEntidad,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Auditoria>>(
            _registros
                .Where(registro => registro.Entidad == entidad && registro.IdEntidad == idEntidad)
                .OrderByDescending(registro => registro.FechaHora)
                .ToList());
}

internal sealed class UnidadDeTrabajoFalsa : IUnidadDeTrabajo
{
    public int BloqueosGestionUsuarios { get; private set; }

    public int Guardados { get; private set; }

    public UsuarioRepositorioFalso Usuarios { get; } = new();

    public SesionRepositorioFalso Sesiones { get; } = new();

    public AuditoriaRepositorioFalso Auditoria { get; } = new();

    IUsuarioRepositorio IUnidadDeTrabajo.Usuarios => Usuarios;

    ISesionRepositorio IUnidadDeTrabajo.Sesiones => Sesiones;

    IAuditoriaRepositorio IUnidadDeTrabajo.Auditoria => Auditoria;

    public IConfiguracionRepositorio Configuracion => throw new NotSupportedException();

    public IProductoRepositorio Productos => throw new NotSupportedException();

    public ICategoriaAreaRepositorio CategoriasArea => throw new NotSupportedException();

    public IProveedorRepositorio Proveedores => throw new NotSupportedException();

    public TrabajadorRepositorioFalso Trabajadores { get; } = new();

    ITrabajadorRepositorio IUnidadDeTrabajo.Trabajadores => Trabajadores;

    public ICompraRepositorio Compras => throw new NotSupportedException();

    public IMovimientoRepositorio Movimientos => throw new NotSupportedException();

    public IPrestamoRepositorio Prestamos => throw new NotSupportedException();

    public IBajaRepositorio Bajas => throw new NotSupportedException();

    public IDocumentoRepositorio Documentos => throw new NotSupportedException();

    public IRespaldoRepositorio Respaldos => throw new NotSupportedException();

    public IImportacionRepositorio Importaciones => throw new NotSupportedException();

    public IMedidaRepositorio Medidas => throw new NotSupportedException();

    public ITallaRepositorio Tallas => throw new NotSupportedException();

    public IEstadoPrestamoRepositorio EstadosPrestamo => throw new NotSupportedException();

    public IAreaProveedorRepositorio AreasProveedor => throw new NotSupportedException();

    public AreaTrabajoRepositorioFalso AreasTrabajo { get; } = new();

    IAreaTrabajoRepositorio IUnidadDeTrabajo.AreasTrabajo => AreasTrabajo;

    public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        Guardados++;
        return Task.FromResult(0);
    }

    public Task IniciarTransaccionAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task BloquearOperacionAsync(
        string tipo,
        int idSolicitud,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task BloquearGestionUsuariosAsync(CancellationToken cancellationToken = default)
    {
        BloqueosGestionUsuarios++;
        return Task.CompletedTask;
    }

    public Task ConfirmarTransaccionAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RevertirTransaccionAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed class ServicioPasswordFalso : IServicioPassword
{
    public string PasswordCorrecta { get; set; } = "ClaveSegura2026!";

    public bool NecesitaRehashActual { get; set; }

    public int VecesGenerado { get; private set; }

    public string Generar(string password)
    {
        VecesGenerado += 1;
        return "hash-regenerado";
    }

    public ResultadoVerificacionPassword Verificar(string? password, string? hashAlmacenado)
        => string.Equals(password, PasswordCorrecta, StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(hashAlmacenado)
            ? new ResultadoVerificacionPassword(true, NecesitaRehashActual)
            : ResultadoVerificacionPassword.Incorrecta;

    public bool NecesitaRehash(string? hashAlmacenado) => NecesitaRehashActual;

    public void ValidarPolitica(string password)
    {
        if (string.IsNullOrWhiteSpace(password)
            || password.Length < PoliticaPassword.LongitudMinima)
        {
            throw new ReglaNegocioException(
                $"La contraseña debe tener al menos {PoliticaPassword.LongitudMinima} caracteres.");
        }
    }
}

internal sealed class GeneradorTokenSesionFalso : IGeneradorTokenSesion
{
    public string Token { get; set; } = "token-de-prueba";

    public string Hash { get; set; } = "hash-del-token";

    public string Generar() => Token;

    public string CalcularHash(string token) => Hash;
}

internal sealed class RelojFijo : TimeProvider
{
    public RelojFijo(DateTimeOffset ahora) => Ahora = ahora;

    public DateTimeOffset Ahora { get; set; }

    public override DateTimeOffset GetUtcNow() => Ahora;
}
