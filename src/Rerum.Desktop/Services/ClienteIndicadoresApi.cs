using System.Globalization;
using System.Net.Http;
using Rerum.Contracts.Indicadores;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Services;

internal sealed class ClienteIndicadoresApi(ContextoModulo contexto)
{
    public Task<InicioIndicadoresDto> InicioAsync(DateOnly? desde, DateOnly? hasta, CancellationToken ct)
        => EnviarAsync<InicioIndicadoresDto>(HttpMethod.Get, "/indicadores/inicio" + Periodo(desde, hasta), ct);

    public Task<AlertaStockDto[]> AlertasStockAsync(CancellationToken ct)
        => EnviarAsync<AlertaStockDto[]>(HttpMethod.Get, "/indicadores/alertas/stock", ct);

    public Task<ReportesIndicadoresDto> ReportesAsync(DateOnly desde, DateOnly hasta, CancellationToken ct)
        => EnviarAsync<ReportesIndicadoresDto>(HttpMethod.Get, "/indicadores/reportes" + Periodo(desde, hasta), ct);

    public Task<IndicadoresResumenDto> ResumenAsync(DateOnly desde, DateOnly hasta, CancellationToken ct)
        => EnviarAsync<IndicadoresResumenDto>(HttpMethod.Get, "/indicadores/resumen" + Periodo(desde, hasta), ct);

    public async Task<byte[]> ReporteExcelAsync(string tipo, DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        if (contexto.Sesion.UrlServidor is not { } origen || contexto.Sesion.Token is not { } token)
        {
            throw new OperationCanceledException("La sesión ha finalizado.");
        }
        string ruta = tipo == "resumen" ? "/indicadores/resumen/excel" + Periodo(desde, hasta)
            : "/indicadores/reportes/" + Uri.EscapeDataString(tipo) + "/excel" + Periodo(desde, hasta);
        return await contexto.Cliente.DescargarAsync(origen, ruta, token, ct).ConfigureAwait(false);
    }

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string ruta, CancellationToken ct) where T : class
    {
        if (contexto.Sesion.UrlServidor is not { } origen || contexto.Sesion.Token is not { } token)
        {
            throw new OperationCanceledException("La sesión ha finalizado.");
        }

        return await contexto.Cliente.EnviarAsync<T>(metodo, origen, ruta, token, null, ct)
            .ConfigureAwait(false) ?? throw new ApiClienteException("El servidor devolvió una respuesta vacía.");
    }

    private static string Periodo(DateOnly? desde, DateOnly? hasta)
    {
        var filtros = new List<string>();
        if (desde is { } inicio)
        {
            filtros.Add("desde=" + inicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (hasta is { } fin)
        {
            filtros.Add("hasta=" + fin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return filtros.Count == 0 ? string.Empty : "?" + string.Join('&', filtros);
    }
}
