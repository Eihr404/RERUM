using System.Globalization;
using System.Text.Json;
using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Seguridad;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Autenticacion;

/// <summary>
/// Inicio de sesión con usuario y contraseña. Valida la cuenta, aplica el
/// bloqueo temporal por intentos fallidos y garantiza una sola sesión activa
/// por usuario. El token en claro se devuelve una vez; en la base solo queda
/// su hash.
/// </summary>
public sealed class ServicioAutenticacion : IServicioAutenticacion
{
    public const string MensajeCredencialesInvalidas = "Usuario o contraseña incorrectos.";
    public const string MensajeCuentaBloqueada =
        "La cuenta está bloqueada temporalmente. Intente nuevamente más tarde.";
    public const string MensajeSesionActiva =
        "Ya existe una sesión activa para este usuario. Cierre la sesión existente o solicite su revocación.";

    private const string Entidad = "ADMINISTRACION";
    private const int LongitudEquipo = 100;
    private const int LongitudDireccionIp = 45;
    private const int LongitudIdEntidad = 100;

    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IServicioPassword _passwords;
    private readonly IGeneradorTokenSesion _tokens;
    private readonly AuthOptions _opciones;
    private readonly TimeProvider _reloj;

    public ServicioAutenticacion(
        IUnidadDeTrabajo unidadDeTrabajo,
        IServicioPassword passwords,
        IGeneradorTokenSesion tokens,
        AuthOptions opciones,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(opciones);

        _unidadDeTrabajo = unidadDeTrabajo;
        _passwords = passwords;
        _tokens = tokens;
        _opciones = opciones;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<ResultadoLogin> IniciarSesionAsync(
        SolicitudLogin solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        string usuario = solicitud.Usuario?.Trim() ?? string.Empty;

        if (usuario.Length == 0 || string.IsNullOrEmpty(solicitud.Password))
        {
            throw new AutenticacionFallidaException(
                MotivoFalloAutenticacion.CredencialesInvalidas,
                MensajeCredencialesInvalidas);
        }

        await _unidadDeTrabajo.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidadDeTrabajo.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
            ResultadoLogin resultado = await IniciarSesionProtegidaAsync(solicitud, usuario, cancellationToken)
                .ConfigureAwait(false);
            await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            return resultado;
        }
        catch (AutenticacionFallidaException)
        {
            // Los intentos fallidos y su auditoría forman parte de la transacción.
            await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
        catch (SesionActivaConcurrenteException)
        {
            await _unidadDeTrabajo.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw new AutenticacionFallidaException(MotivoFalloAutenticacion.SesionActiva, MensajeSesionActiva);
        }
        catch
        {
            await _unidadDeTrabajo.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<ResultadoLogin> IniciarSesionProtegidaAsync(
        SolicitudLogin solicitud, string usuario, CancellationToken cancellationToken)
    {
        DateTimeOffset ahora = _reloj.GetUtcNow();
        Usuario? cuenta = await _unidadDeTrabajo.Usuarios
            .ObtenerPorNombreUsuarioAsync(usuario, cancellationToken)
            .ConfigureAwait(false);

        if (cuenta is null)
        {
            await AuditarAsync(
                    cuenta: null,
                    accion: "LOGIN_FALLIDO",
                    idEntidad: "desconocido",
                    detalle: "Usuario inexistente",
                    solicitud,
                    ahora,
                    cancellationToken)
                .ConfigureAwait(false);
            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            throw new AutenticacionFallidaException(
                MotivoFalloAutenticacion.CredencialesInvalidas,
                MensajeCredencialesInvalidas);
        }

        if (!cuenta.Activo)
        {
            await AuditarAsync(
                    cuenta,
                    "LOGIN_FALLIDO",
                    ObtenerIdEntidad(cuenta),
                    "Cuenta inactiva",
                    solicitud,
                    ahora,
                    cancellationToken)
                .ConfigureAwait(false);
            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            throw new AutenticacionFallidaException(
                MotivoFalloAutenticacion.CuentaInactiva,
                MensajeCredencialesInvalidas);
        }

        if (cuenta.BloqueadoHasta is { } bloqueadoHasta && bloqueadoHasta > ahora)
        {
            await AuditarAsync(
                    cuenta,
                    "LOGIN_FALLIDO",
                    ObtenerIdEntidad(cuenta),
                    "Cuenta bloqueada",
                    solicitud,
                    ahora,
                    cancellationToken)
                .ConfigureAwait(false);
            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            if (_passwords.Verificar(solicitud.Password, cuenta.PasswordHash).EsValida)
            {
                throw new AutenticacionFallidaException(MotivoFalloAutenticacion.CuentaBloqueada, MensajeCuentaBloqueada);
            }

            throw new AutenticacionFallidaException(MotivoFalloAutenticacion.CredencialesInvalidas, MensajeCredencialesInvalidas);
        }

        ResultadoVerificacionPassword verificacion = _passwords.Verificar(
            solicitud.Password,
            cuenta.PasswordHash);

        if (!verificacion.EsValida)
        {
            RegistrarIntentoFallido(cuenta, ahora);

            await AuditarAsync(
                    cuenta,
                    "LOGIN_FALLIDO",
                    ObtenerIdEntidad(cuenta),
                    "Contraseña incorrecta",
                    solicitud,
                    ahora,
                    cancellationToken)
                .ConfigureAwait(false);
            _unidadDeTrabajo.Usuarios.Actualizar(cuenta);
            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            throw new AutenticacionFallidaException(
                MotivoFalloAutenticacion.CredencialesInvalidas,
                MensajeCredencialesInvalidas);
        }

        SesionUsuario? sesionActiva = await _unidadDeTrabajo.Sesiones
            .ObtenerActivaPorUsuarioAsync(cuenta.Id, cancellationToken)
            .ConfigureAwait(false);

        if (sesionActiva is not null
            && (!sesionActiva.EstaActiva
                || PoliticaSesion.EstaVencida(sesionActiva, ahora, _opciones)))
        {
            await _unidadDeTrabajo.Sesiones.CerrarActivaAsync(sesionActiva.Id, cuenta.Id, ahora, cancellationToken)
                .ConfigureAwait(false);
            sesionActiva = null;
        }

        if (sesionActiva is not null)
        {
            await AuditarAsync(
                    cuenta,
                    "LOGIN_RECHAZADO",
                    ObtenerIdEntidad(cuenta),
                    "Sesión activa existente",
                    solicitud,
                    ahora,
                    cancellationToken)
                .ConfigureAwait(false);
            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            throw new AutenticacionFallidaException(
                MotivoFalloAutenticacion.SesionActiva,
                MensajeSesionActiva);
        }

        if (verificacion.NecesitaRehash
            && solicitud.Password.Length >= PoliticaPassword.LongitudMinima)
        {
            cuenta.PasswordHash = _passwords.Generar(solicitud.Password);
        }

        cuenta.RegistrarAcceso(ahora);
        _unidadDeTrabajo.Usuarios.Actualizar(cuenta);

        string token = _tokens.Generar();
        SesionUsuario sesion = new()
        {
            IdUsuario = cuenta.Id,
            TokenHash = _tokens.CalcularHash(token),
            Equipo = Truncar(solicitud.Equipo, LongitudEquipo),
            DireccionIp = Truncar(solicitud.DireccionIp, LongitudDireccionIp),
            FechaInicio = ahora,
            UltimaActividad = ahora,
            Estado = EstadoSesion.Activa
        };

        await _unidadDeTrabajo.Sesiones.AgregarAsync(sesion, cancellationToken).ConfigureAwait(false);

        await AuditarAsync(
                cuenta,
                "LOGIN",
                ObtenerIdEntidad(cuenta),
                "Inicio de sesión correcto",
                solicitud,
                ahora,
                cancellationToken)
            .ConfigureAwait(false);

        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

        return new ResultadoLogin
        {
            Token = token,
            Usuario = cuenta
        };
    }

    /// <inheritdoc />
    public async Task CambiarPasswordAsync(
        SolicitudCambioPassword solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        await _unidadDeTrabajo.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidadDeTrabajo.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
            await CambiarPasswordProtegidaAsync(solicitud, cancellationToken).ConfigureAwait(false);
            await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (CambioPasswordFallidaException)
        {
            await _unidadDeTrabajo.ConfirmarTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        catch
        {
            await _unidadDeTrabajo.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task CambiarPasswordProtegidaAsync(SolicitudCambioPassword solicitud, CancellationToken cancellationToken)
    {
        DateTimeOffset ahora = _reloj.GetUtcNow();
        Usuario? cuenta = await _unidadDeTrabajo.Usuarios
            .ObtenerPorIdAsync(solicitud.IdUsuario, cancellationToken)
            .ConfigureAwait(false);

        if (cuenta is null || !cuenta.Activo)
        {
            throw new CambioPasswordFallidaException(
                MotivoFalloCambioPassword.CuentaNoDisponible,
                "La cuenta no está disponible.");
        }

        ResultadoVerificacionPassword verificacion = _passwords.Verificar(
            solicitud.PasswordActual,
            cuenta.PasswordHash);

        if (!verificacion.EsValida)
        {
            await AuditarCambioPasswordAsync(
                    cuenta,
                    "CAMBIO_PASSWORD_FALLIDO",
                    "Contraseña actual incorrecta",
                    solicitud,
                    ahora,
                    cancellationToken)
                .ConfigureAwait(false);
            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            throw new CambioPasswordFallidaException(
                MotivoFalloCambioPassword.PasswordActualIncorrecta,
                "La contraseña actual no es correcta.");
        }

        try
        {
            _passwords.ValidarPolitica(solicitud.PasswordNueva);
        }
        catch (ReglaNegocioException ex)
        {
            throw new CambioPasswordFallidaException(
                MotivoFalloCambioPassword.PasswordNoCumplePolitica,
                ex.Message);
        }

        if (string.Equals(
                solicitud.PasswordNueva,
                solicitud.PasswordActual,
                StringComparison.Ordinal)
            || _passwords.Verificar(solicitud.PasswordNueva, cuenta.PasswordHash).EsValida)
        {
            throw new CambioPasswordFallidaException(
                MotivoFalloCambioPassword.PasswordReutilizada,
                "La contraseña nueva debe ser diferente a la actual.");
        }

        cuenta.PasswordHash = _passwords.Generar(solicitud.PasswordNueva);
        cuenta.DebeCambiarPassword = false;
        _unidadDeTrabajo.Usuarios.Actualizar(cuenta);

        await AuditarCambioPasswordAsync(
                cuenta,
                "CAMBIO_PASSWORD",
                "Contraseña actualizada por el usuario",
                solicitud,
                ahora,
                cancellationToken)
            .ConfigureAwait(false);

        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
    }

    private void RegistrarIntentoFallido(Usuario cuenta, DateTimeOffset ahora)
    {
        int maximo = Math.Max(1, _opciones.MaxIntentosFallidos);

        cuenta.IntentosFallidos += 1;

        if (cuenta.IntentosFallidos >= maximo)
        {
            cuenta.BloqueadoHasta = ahora.AddMinutes(Math.Max(1, _opciones.MinutosBloqueo));
            cuenta.IntentosFallidos = 0;
        }
    }

    private Task AuditarAsync(
        Usuario? cuenta,
        string accion,
        string idEntidad,
        string detalle,
        SolicitudLogin solicitud,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        Auditoria registro = new()
        {
            IdUsuario = accion == "LOGIN" ? cuenta?.Id : null,
            Accion = accion,
            Entidad = Entidad,
            IdEntidad = Truncar(idEntidad, LongitudIdEntidad),
            DatosDespues = JsonSerializer.Serialize(
                new
                {
                    detalle,
                    equipo = Truncar(solicitud.Equipo, LongitudEquipo),
                    direccionIp = Truncar(solicitud.DireccionIp, LongitudDireccionIp)
                },
                OpcionesJson),
            FechaHora = ahora,
            DireccionIp = Truncar(solicitud.DireccionIp, LongitudDireccionIp),
            Equipo = Truncar(solicitud.Equipo, LongitudEquipo)
        };

        return _unidadDeTrabajo.Auditoria.AgregarAsync(registro, cancellationToken);
    }

    private Task AuditarCambioPasswordAsync(
        Usuario cuenta,
        string accion,
        string detalle,
        SolicitudCambioPassword solicitud,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        Auditoria registro = new()
        {
            IdUsuario = cuenta.Id,
            Accion = accion,
            Entidad = Entidad,
            IdEntidad = ObtenerIdEntidad(cuenta),
            DatosDespues = JsonSerializer.Serialize(
                new
                {
                    detalle,
                    equipo = Truncar(solicitud.Equipo, LongitudEquipo),
                    direccionIp = Truncar(solicitud.DireccionIp, LongitudDireccionIp)
                },
                OpcionesJson),
            FechaHora = ahora,
            DireccionIp = Truncar(solicitud.DireccionIp, LongitudDireccionIp),
            Equipo = Truncar(solicitud.Equipo, LongitudEquipo)
        };

        return _unidadDeTrabajo.Auditoria.AgregarAsync(registro, cancellationToken);
    }

    private static string ObtenerIdEntidad(Usuario cuenta)
        => cuenta.Id.ToString(CultureInfo.InvariantCulture);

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
