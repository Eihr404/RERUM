using Microsoft.AspNetCore.Authorization;
using Rerum.Application.Exportacion;
using Rerum.Application.Indicadores;
using Rerum.Contracts.Indicadores;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

public static class IndicadoresEndpoints
{
    public static IEndpointRouteBuilder MapIndicadoresEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);
        RouteGroupBuilder grupo = rutas.MapGroup("/indicadores")
            .RequireAuthorization(PoliticasRerum.Administrador);
        grupo.MapGet("/resumen", ObtenerResumenAsync);
        grupo.MapGet("/resumen/excel", ExportarResumenAsync);
        return rutas;
    }

    private static async Task<IResult> ObtenerResumenAsync(
        DateOnly desde,
        DateOnly hasta,
        IIndicadoresService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IndicadoresResumen resumen = await servicio.ObtenerResumenAsync(desde, hasta, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(Mapear(resumen));
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Filtro inválido", detail: ex.Message);
        }
    }

    private static async Task<IResult> ExportarResumenAsync(
        DateOnly desde,
        DateOnly hasta,
        IIndicadoresService servicio,
        IExportadorExcel exportador,
        CancellationToken cancellationToken)
    {
        try
        {
            IndicadoresResumen resumen = await servicio.ObtenerResumenAsync(desde, hasta, cancellationToken)
                .ConfigureAwait(false);
            string[][] valores =
            [
                ["Productos activos", resumen.ProductosActivos.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Productos bajo mínimo", resumen.ProductosBajoMinimo.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Usuarios activos", resumen.UsuariosActivos.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Trabajadores activos", resumen.TrabajadoresActivos.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Préstamos en período", resumen.PrestamosEnPeriodo.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Préstamos aprobados en período", resumen.PrestamosAprobadosEnPeriodo.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Devoluciones en período", resumen.DevolucionesEnPeriodo.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Préstamos pendientes", resumen.PrestamosPendientes.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Préstamos atrasados", resumen.PrestamosAtrasados.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Bajas en período", resumen.BajasEnPeriodo.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Bajas físicas", resumen.BajasFisicas.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Bajas lógicas", resumen.BajasLogicas.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ["Bajas pendientes", resumen.BajasPendientes.ToString(System.Globalization.CultureInfo.InvariantCulture)]
            ];
            IReadOnlyList<IReadOnlyList<string>> filas = valores;
            byte[] archivo = exportador.ExportarTabla("Indicadores", ["Indicador", "Valor"], filas);
            string nombre = $"indicadores-{desde:yyyyMMdd}-{hasta:yyyyMMdd}.xlsx";
            return Results.File(archivo,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", nombre);
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Filtro inválido", detail: ex.Message);
        }
    }

    private static IndicadoresResumenDto Mapear(IndicadoresResumen resumen) => new(
        resumen.Desde, resumen.Hasta, resumen.ProductosActivos, resumen.ProductosBajoMinimo,
        resumen.UsuariosActivos, resumen.TrabajadoresActivos, resumen.PrestamosEnPeriodo,
        resumen.PrestamosAprobadosEnPeriodo, resumen.DevolucionesEnPeriodo,
        resumen.PrestamosPendientes, resumen.PrestamosAtrasados, resumen.BajasEnPeriodo,
        resumen.BajasFisicas, resumen.BajasLogicas, resumen.BajasPendientes);
}
