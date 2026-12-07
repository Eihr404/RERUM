using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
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

    public Task<Usuario?> ObtenerVigenteAsync(int id, CancellationToken cancellationToken = default)
        => Consultar().AsNoTracking().SingleOrDefaultAsync(usuario => usuario.Id == id, cancellationToken);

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
            .AsNoTracking()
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
public sealed class AuditoriaRepositorio : Repositorio<Auditoria, long>, IAuditoriaRepositorio, IConsultaAuditoria
{
    private readonly RerumDbContext _contexto;

    public AuditoriaRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
        _contexto = contexto;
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

    public async Task<(IReadOnlyList<RegistroAuditoria> Registros, int Total)> ListarAsync(
        FiltroAuditoria filtro, CancellationToken cancellationToken)
    {
        var consulta = Consultar().AsNoTracking();
        if (filtro.Desde is { } desde)
        {
            consulta = consulta.Where(a => a.FechaHora >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            consulta = consulta.Where(a => a.FechaHora <= hasta);
        }

        if (filtro.Actor.HasValue || filtro.UsuarioActor is not null)
        {
            consulta = consulta.Where(a => !EF.Functions.ILike(a.Accion.Trim(), @"LOGIN\_FALLIDO", "\\")
                && !EF.Functions.ILike(a.Accion.Trim(), @"LOGIN\_RECHAZADO", "\\"));
        }

        if (filtro.Actor is { } actor)
        {
            consulta = consulta.Where(a => a.IdUsuario == actor);
        }

        if (filtro.UsuarioActor is { } usuario)
        {
            string literal = EscaparPatronExacto(usuario);
            consulta = consulta.Where(a => a.Usuario != null && EF.Functions.ILike(a.Usuario.Username, literal, "\\"));
        }

        if (filtro.Accion is { } accion)
        {
            string literal = EscaparPatronExacto(accion);
            consulta = consulta.Where(a => EF.Functions.ILike(a.Accion.Trim(), literal, "\\"));
        }

        if (filtro.Entidad is { } entidad)
        {
            string literal = EscaparPatronExacto(entidad);
            consulta = consulta.Where(a => EF.Functions.ILike(a.Entidad.Trim(), literal, "\\"));
        }

        int total = await consulta.CountAsync(cancellationToken).ConfigureAwait(false);
        var registros = await consulta.OrderByDescending(a => a.FechaHora).ThenByDescending(a => a.Id)
            .Skip((filtro.Pagina - 1) * filtro.Tamano).Take(filtro.Tamano)
            .Select(a => new RegistroAuditoria(a.Id, a.IdUsuario, a.Accion, a.Entidad, a.IdEntidad, a.FechaHora,
                a.Usuario == null ? null : a.Usuario.Username, null, null))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return (await CompletarIdentidadesAsync(registros, cancellationToken).ConfigureAwait(false), total);
    }

    public async Task<DetalleRegistroAuditoria?> ObtenerDetalleAsync(long id, CancellationToken cancellationToken)
    {
        var fila = await Consultar().AsNoTracking().Where(a => a.Id == id)
            .Select(a => new
            {
                Registro = new RegistroAuditoria(a.Id, a.IdUsuario, a.Accion, a.Entidad, a.IdEntidad, a.FechaHora,
                    a.Usuario == null ? null : a.Usuario.Username, null, null),
                a.DatosAntes,
                a.DatosDespues
            }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (fila is null)
        {
            return null;
        }

        var registros = await CompletarIdentidadesAsync([fila.Registro], cancellationToken).ConfigureAwait(false);
        return new(registros[0], ProteccionAuditoria.Minimizar(fila.DatosAntes), ProteccionAuditoria.Minimizar(fila.DatosDespues));
    }

    private async Task<IReadOnlyList<RegistroAuditoria>> CompletarIdentidadesAsync(
        IReadOnlyList<RegistroAuditoria> registros, CancellationToken cancellationToken)
    {
        var cuentas = registros.Where(r => r.EsIntentoSinSesion).Select(IdCuentaAfectada).OfType<int>().Distinct().ToArray();
        var usuarios = cuentas.Length == 0 ? null : await _contexto.Usuarios.AsNoTracking()
            .Where(u => cuentas.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken).ConfigureAwait(false);
        return registros.Select(r => r.EsIntentoSinSesion
            ? r with
            {
                Actor = null,
                UsuarioActor = null,
                CuentaAfectada = IdCuentaAfectada(r),
                UsuarioAfectado = IdCuentaAfectada(r) is { } id ? usuarios?.GetValueOrDefault(id) : null
            }
            : r).ToArray();
    }

    private static int? IdCuentaAfectada(RegistroAuditoria registro)
        => int.TryParse(registro.IdEntidad, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0
            ? id : registro.Actor;

    private static string EscaparPatronExacto(string valor)
        => valor.Trim().Replace("\\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal).Replace("_", @"\_", StringComparison.Ordinal);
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
