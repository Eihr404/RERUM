using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Repositorios;

/// <summary>Repositorio de cuentas de acceso.</summary>
public sealed class UsuarioRepositorio : Repositorio<Usuario, int>, IUsuarioRepositorio
{
    public UsuarioRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<Usuario?> ObtenerPorNombreUsuarioAsync(
        string nombreUsuario,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreUsuario);

        return await Consultar()
            .SingleOrDefaultAsync(
                usuario => usuario.Username == nombreUsuario,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> ExisteNombreUsuarioAsync(
        string nombreUsuario,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreUsuario);

        return await Consultar()
            .AnyAsync(usuario => usuario.Username == nombreUsuario, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Usuario?> ObtenerPresidenteAsync(CancellationToken cancellationToken = default)
        => await Consultar()
            .FirstOrDefaultAsync(usuario => usuario.EsPresidente, cancellationToken)
            .ConfigureAwait(false);
}

/// <summary>Repositorio de sesiones de usuario.</summary>
public sealed class SesionRepositorio : Repositorio<SesionUsuario, Guid>, ISesionRepositorio
{
    public SesionRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<SesionUsuario?> ObtenerActivaPorUsuarioAsync(
        int idUsuario,
        CancellationToken cancellationToken = default)
        => await Consultar()
            .FirstOrDefaultAsync(
                sesion => sesion.IdUsuario == idUsuario && sesion.Estado == EstadoSesion.Activa,
                cancellationToken)
            .ConfigureAwait(false);

    public async Task<SesionUsuario?> ObtenerPorTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        return await Consultar()
            .Include(sesion => sesion.Usuario)
            .SingleOrDefaultAsync(
                sesion => sesion.TokenHash == tokenHash,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> RegistrarActividadActivaAsync(Guid id, DateTimeOffset ahora,
        DateTimeOffset limiteAbsoluto, DateTimeOffset limiteInactividad, CancellationToken cancellationToken = default)
        => await Consultar().Where(s => s.Id == id && s.Estado == EstadoSesion.Activa && s.FechaFin == null
                && s.FechaInicio > limiteAbsoluto && s.UltimaActividad > limiteInactividad
                && s.Usuario != null && s.Usuario.Activo)
            .ExecuteUpdateAsync(cambios => cambios.SetProperty(s => s.UltimaActividad,
                s => s.UltimaActividad < ahora ? ahora : s.UltimaActividad), cancellationToken)
            .ConfigureAwait(false) == 1;

    public async Task<bool> CerrarActivaAsync(Guid id, int idUsuario, DateTimeOffset ahora,
        CancellationToken cancellationToken = default)
        => await Consultar().Where(s => s.Id == id && s.IdUsuario == idUsuario
                && s.Estado == EstadoSesion.Activa && s.FechaFin == null)
            .ExecuteUpdateAsync(cambios => cambios.SetProperty(s => s.Estado, EstadoSesion.Cerrada)
                .SetProperty(s => s.FechaFin, (DateTimeOffset?)ahora), cancellationToken)
            .ConfigureAwait(false) == 1;

    public Task<int> RevocarActivasAsync(
        int idUsuario,
        DateTimeOffset fecha,
        CancellationToken cancellationToken = default)
        => Consultar().Where(s => s.IdUsuario == idUsuario && s.Estado == EstadoSesion.Activa && s.FechaFin == null)
            .ExecuteUpdateAsync(cambios => cambios.SetProperty(s => s.Estado, EstadoSesion.Revocada)
                .SetProperty(s => s.FechaFin, (DateTimeOffset?)fecha), cancellationToken);
}

/// <summary>Repositorio de parámetros configurables.</summary>
public sealed class ConfiguracionRepositorio : Repositorio<Configuracion, string>, IConfiguracionRepositorio
{
    public ConfiguracionRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<string?> ObtenerValorAsync(
        string clave,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);

        return await Consultar()
            .Where(configuracion => configuracion.Clave == clave)
            .Select(configuracion => configuracion.Valor)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>Repositorio de auditoría.</summary>
public sealed class AuditoriaRepositorio : Repositorio<Auditoria, long>, IAuditoriaRepositorio
{
    public AuditoriaRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<IReadOnlyList<Auditoria>> ListarPorEntidadAsync(
        string entidad,
        string idEntidad,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entidad);

        return await Consultar()
            .Where(auditoria => auditoria.Entidad == entidad && auditoria.IdEntidad == idEntidad)
            .OrderByDescending(auditoria => auditoria.FechaHora)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>Repositorio de estados de préstamo.</summary>
public sealed class EstadoPrestamoRepositorio : Repositorio<EstadoPrestamo, int>, IEstadoPrestamoRepositorio
{
    public EstadoPrestamoRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<EstadoPrestamo?> ObtenerPorCodigoAsync(
        string codigo,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        EstadoPrestamoCodigo valor = EnumDb.DesdeCodigo<EstadoPrestamoCodigo>(codigo);

        return await Consultar()
            .FirstOrDefaultAsync(estado => estado.Codigo == valor, cancellationToken)
            .ConfigureAwait(false);
    }
}
