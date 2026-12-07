using System.Net;

namespace Rerum.Desktop.Services.Conexion;

internal enum EstadoConexion
{
    NoConfigurado,
    Comprobando,
    Inaccesible,
    SoloApi,
    Disponible,
    ConfiguracionInvalida,
    IdentidadNoConfiable,
    RespuestaInvalida,
    TiempoAgotado
}

internal sealed class ComprobadorConexion(ClienteApi cliente)
{
    public async Task<EstadoConexion> ProbarAsync(ConfiguracionServidor servidor, CancellationToken cancellationToken = default)
    {
        var api = await cliente.ConsultarSaludAsync(servidor, false, cancellationToken).ConfigureAwait(false);
        if (api.Estado != EstadoRespuestaApi.Correcta)
        {
            return TraducirError(api.Estado);
        }

        if (api.CodigoHttp != HttpStatusCode.OK || api.Datos is not { Status: "ok", Checks: not null })
        {
            return EstadoConexion.RespuestaInvalida;
        }

        var baseDatos = await cliente.ConsultarSaludAsync(servidor, true, cancellationToken).ConfigureAwait(false);
        if (baseDatos.Estado == EstadoRespuestaApi.ErrorHttp
            && baseDatos.CodigoHttp == HttpStatusCode.ServiceUnavailable
            && baseDatos.Datos is { Status: "error", Checks: not null } noDisponible
            && noDisponible.Checks.TryGetValue("postgresql", out string? postgresql)
            && postgresql == "Unhealthy")
        {
            return EstadoConexion.SoloApi;
        }

        if (baseDatos.Estado != EstadoRespuestaApi.Correcta)
        {
            return TraducirError(baseDatos.Estado);
        }

        return baseDatos.CodigoHttp == HttpStatusCode.OK
            && baseDatos.Datos is { Status: "ok", Checks: not null } disponible
            && disponible.Checks.TryGetValue("postgresql", out string? estado) && estado == "Healthy"
            ? EstadoConexion.Disponible
            : EstadoConexion.RespuestaInvalida;
    }

    private static EstadoConexion TraducirError(EstadoRespuestaApi estado) => estado switch
    {
        EstadoRespuestaApi.ConfiguracionInvalida => EstadoConexion.ConfiguracionInvalida,
        EstadoRespuestaApi.IdentidadNoConfiable => EstadoConexion.IdentidadNoConfiable,
        EstadoRespuestaApi.RespuestaInvalida => EstadoConexion.RespuestaInvalida,
        EstadoRespuestaApi.TiempoAgotado => EstadoConexion.TiempoAgotado,
        _ => EstadoConexion.Inaccesible
    };
}
