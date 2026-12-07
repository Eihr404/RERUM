using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Seguridad;
using Rerum.Domain.Entidades;

namespace Rerum.Application.Autenticacion;

/// <summary>
/// Valida tokens opacos contra el hash guardado en SESION_USUARIO. Aplica la
/// expiración absoluta y por inactividad, cierra las sesiones vencidas y
/// actualiza la última actividad de las sesiones válidas.
/// </summary>
public sealed class ServicioSesiones : IServicioSesiones
{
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
            await CerrarAsync(sesion, ahora, cancellationToken).ConfigureAwait(false);
            return null;
        }

        TimeSpan duracionMaxima = TimeSpan.FromHours(Math.Max(1, _opciones.TokenHoras));
        TimeSpan inactividadMaxima = TimeSpan.FromMinutes(Math.Max(1, _opciones.InactividadMinutos));

        if (ahora >= sesion.FechaInicio.Add(duracionMaxima)
            || ahora >= sesion.UltimaActividad.Add(inactividadMaxima))
        {
            await CerrarAsync(sesion, ahora, cancellationToken).ConfigureAwait(false);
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

    private async Task CerrarAsync(
        SesionUsuario sesion,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        sesion.Cerrar(ahora);
        _unidadDeTrabajo.Sesiones.Actualizar(sesion);
        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
    }
}
