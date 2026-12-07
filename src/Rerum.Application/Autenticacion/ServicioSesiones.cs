using System.Globalization;
using System.Text.Json;
using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Seguridad;
using Rerum.Domain.Entidades;

namespace Rerum.Application.Autenticacion;

/// <summary>
/// Valida tokens opacos contra el hash guardado en SESION_USUARIO. Aplica la
/// expiración absoluta y por inactividad, cierra las sesiones vencidas,
/// actualiza la última actividad de las sesiones válidas y permite el logout o
/// la revocación administrativa.
/// </summary>
public sealed class ServicioSesiones : IServicioSesiones
{
    private const string Entidad = "ADMINISTRACION";
    private const int LongitudEquipo = 100;
    private const int LongitudDireccionIp = 45;
    private const int LongitudIdEntidad = 100;

    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IGeneradorTokenSesion _tokens;
    private readonly AuthOptions _opciones;
    private readonly TimeProvider _reloj;

    public ServicioSesiones(
        IUnidadDeTrabajo unidadDeTrabajo,
        IGeneradorTokenSesion tokens,
        AuthOptions opciones,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(opciones);

        _unidadDeTrabajo = unidadDeTrabajo;
        _tokens = tokens;
        _opciones = opciones;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<ResultadoValidacionSesion?> ValidarTokenAsync(
        string? token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        string hash;

        try
        {
            hash = _tokens.CalcularHash(token);
        }
        catch (ArgumentException)
        {
            return null;
        }

        SesionUsuario? sesion = await _unidadDeTrabajo.Sesiones
            .ObtenerPorTokenHashAsync(hash, cancellationToken)
            .ConfigureAwait(false);

        if (sesion is null || !sesion.EstaActiva)
        {
            return null;
        }

        DateTimeOffset ahora = _reloj.GetUtcNow();
        Usuario? usuario = sesion.Usuario;

        if (usuario is null || !usuario.Activo)
        {
            await CerrarPorVencimientoAsync(sesion, ahora, cancellationToken).ConfigureAwait(false);
            return null;
        }

        if (PoliticaSesion.EstaVencida(sesion, ahora, _opciones))
        {
            await CerrarPorVencimientoAsync(sesion, ahora, cancellationToken).ConfigureAwait(false);
            return null;
        }

        sesion.RegistrarActividad(ahora);
        _unidadDeTrabajo.Sesiones.Actualizar(sesion);
        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

        return new ResultadoValidacionSesion
        {
            Sesion = sesion,
            Usuario = usuario
        };
    }

    /// <inheritdoc />
    public async Task<bool> CerrarSesionAsync(
        Guid idSesion,
        int idUsuario,
        string? equipo = null,
        string? direccionIp = null,
        CancellationToken cancellationToken = default)
    {
        SesionUsuario? sesion = await _unidadDeTrabajo.Sesiones
            .ObtenerPorIdAsync(idSesion, cancellationToken)
            .ConfigureAwait(false);

        if (sesion is null || sesion.IdUsuario != idUsuario || !sesion.EstaActiva)
        {
            return false;
        }

        DateTimeOffset ahora = _reloj.GetUtcNow();
        sesion.Cerrar(ahora);
        _unidadDeTrabajo.Sesiones.Actualizar(sesion);

        await AuditarAsync(
                idUsuario,
                "LOGOUT",
                idUsuario.ToString(CultureInfo.InvariantCulture),
                "Cierre de sesión",
                sesion.Id,
                sesionesRevocadas: null,
                equipo,
                direccionIp,
                ahora,
                cancellationToken)
            .ConfigureAwait(false);

        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public async Task<int> RevocarSesionesUsuarioAsync(
        int idUsuario,
        int idAdministrador,
        string? equipo = null,
        string? direccionIp = null,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset ahora = _reloj.GetUtcNow();

        int revocadas = await _unidadDeTrabajo.Sesiones
            .RevocarActivasAsync(idUsuario, ahora, cancellationToken)
            .ConfigureAwait(false);

        if (revocadas == 0)
        {
            return 0;
        }

        await AuditarAsync(
                idAdministrador,
                "SESION_REVOCADA",
                idUsuario.ToString(CultureInfo.InvariantCulture),
                $"Revocación de {revocadas} sesión(es) activa(s)",
                idSesion: null,
                revocadas,
                equipo,
                direccionIp,
                ahora,
                cancellationToken)
            .ConfigureAwait(false);

        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
        return revocadas;
    }

    private async Task CerrarPorVencimientoAsync(
        SesionUsuario sesion,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        sesion.Cerrar(ahora);
        _unidadDeTrabajo.Sesiones.Actualizar(sesion);
        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task AuditarAsync(
        int idUsuario,
        string accion,
        string idEntidad,
        string detalle,
        Guid? idSesion,
        int? sesionesRevocadas,
        string? equipo,
        string? direccionIp,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        Auditoria registro = new()
        {
            IdUsuario = idUsuario,
            Accion = accion,
            Entidad = Entidad,
            IdEntidad = Truncar(idEntidad, LongitudIdEntidad),
            DatosDespues = JsonSerializer.Serialize(
                new
                {
                    detalle,
                    sesion = idSesion,
                    sesionesRevocadas
                },
                OpcionesJson),
            FechaHora = ahora,
            DireccionIp = Truncar(direccionIp, LongitudDireccionIp),
            Equipo = Truncar(equipo, LongitudEquipo)
        };

        return _unidadDeTrabajo.Auditoria.AgregarAsync(registro, cancellationToken);
    }

    private static string? Truncar(string? valor, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        string limpio = valor.Trim();
        return limpio.Length <= longitudMaxima ? limpio : limpio[..longitudMaxima];
    }
}
