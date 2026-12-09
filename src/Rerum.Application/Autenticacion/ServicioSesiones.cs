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
        bool registrarActividad = true,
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

        if (registrarActividad && !await _unidadDeTrabajo.Sesiones.RegistrarActividadActivaAsync(
                sesion.Id, ahora,
                ahora.AddHours(-Math.Max(1, _opciones.TokenHoras)),
                ahora.AddMinutes(-Math.Max(1, _opciones.InactividadMinutos)), cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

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
        DateTimeOffset ahora = _reloj.GetUtcNow();
        await _unidadDeTrabajo.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await _unidadDeTrabajo.Sesiones.CerrarActivaAsync(idSesion, idUsuario, ahora, cancellationToken)
                .ConfigureAwait(false))
            {
                await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
                return false;
            }

            await AuditarAsync(
                    idUsuario,
                    "LOGOUT",
                    idUsuario.ToString(CultureInfo.InvariantCulture),
                    "Cierre de sesión",
                    idSesion,
                    sesionesRevocadas: null,
                    equipo,
                    direccionIp,
                    ahora,
                    cancellationToken)
                .ConfigureAwait(false);

            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await _unidadDeTrabajo.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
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

        await _unidadDeTrabajo.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidadDeTrabajo.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
            var actor = await _unidadDeTrabajo.Usuarios.ObtenerVigenteAsync(idAdministrador, cancellationToken).ConfigureAwait(false);
            if (actor is not { Activo: true, Rol: Rerum.Domain.Enums.RolUsuario.Admin, SoloLectura: false, DebeCambiarPassword: false })
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Los permisos de la cuenta cambiaron.");
            }

            Usuario? objetivo = await _unidadDeTrabajo.Usuarios.ObtenerPorIdAsync(idUsuario, cancellationToken).ConfigureAwait(false);
            if (objetivo is null)
            {
                throw new Rerum.Application.Usuarios.UsuarioAdministracionNoEncontradoException(idUsuario);
            }
            if (objetivo.EsPresidente || objetivo.Id == actor.Id)
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("No se pueden revocar sesiones presidenciales ni la sesión propia desde este flujo.");
            }
            if (objetivo.Rol == Rerum.Domain.Enums.RolUsuario.Admin && !actor.EsPresidente)
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Solo el presidente puede revocar sesiones de otros administradores.");
            }

            int revocadas = await _unidadDeTrabajo.Sesiones
                .RevocarActivasAsync(idUsuario, ahora, cancellationToken)
                .ConfigureAwait(false);

            if (revocadas == 0)
            {
                await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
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
            await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            return revocadas;
        }
        catch
        {
            await _unidadDeTrabajo.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task CerrarPorVencimientoAsync(
        SesionUsuario sesion,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        await _unidadDeTrabajo.Sesiones.CerrarActivaAsync(sesion.Id, sesion.IdUsuario, ahora, cancellationToken)
            .ConfigureAwait(false);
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
