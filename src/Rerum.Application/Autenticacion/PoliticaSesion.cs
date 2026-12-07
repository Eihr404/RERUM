using Rerum.Application.Configuration;
using Rerum.Domain.Entidades;

namespace Rerum.Application.Autenticacion;

/// <summary>
/// Reglas de vigencia compartidas por el inicio de sesión y la validación de
/// tokens: duración absoluta y cierre por inactividad.
/// </summary>
internal static class PoliticaSesion
{
    public static bool EstaVencida(
        SesionUsuario sesion,
        DateTimeOffset ahora,
        AuthOptions opciones)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(opciones);

        TimeSpan duracionMaxima = TimeSpan.FromHours(Math.Max(1, opciones.TokenHoras));
        TimeSpan inactividadMaxima = TimeSpan.FromMinutes(Math.Max(1, opciones.InactividadMinutos));

        return ahora >= sesion.FechaInicio.Add(duracionMaxima)
            || ahora >= sesion.UltimaActividad.Add(inactividadMaxima);
    }
}
