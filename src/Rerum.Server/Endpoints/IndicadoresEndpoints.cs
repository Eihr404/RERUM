using Microsoft.AspNetCore.Authorization;
using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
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
        grupo.MapGet("/reportes", ObtenerReportesAsync);
        grupo.MapGet("/reportes/{tipo}/excel", ExportarReporteAsync);
        rutas.MapGet("/indicadores/inicio", ObtenerInicioAsync)
            .RequireAuthorization(politica => politica.RequireAuthenticatedUser().RequireRole("r_admin", "r_asistente"));
        rutas.MapGet("/indicadores/alertas/stock", ObtenerAlertasStockAsync)
            .RequireAuthorization(politica => politica.RequireAuthenticatedUser().RequireRole("r_admin", "r_asistente"));
        return rutas;
    }

    private static async Task<IResult> ObtenerInicioAsync(DateOnly? desde, DateOnly? hasta,
        IIndicadoresService servicio, IContextoUsuario identidad, ZonaHorariaRerum zona, TimeProvider reloj,
        CancellationToken cancellationToken)
    {
        if (identidad.Usuario is not { Activo: true } usuario)
        {
            return Results.Unauthorized();
        }

        try
        {
            DateOnly fechaFinal = hasta ?? DateOnly.FromDateTime(zona.ALocal(reloj.GetUtcNow()).DateTime);
            DateOnly fechaInicial = desde ?? fechaFinal.AddDays(-6);
            var resultado = await servicio.ObtenerInicioAsync(fechaInicial, fechaFinal, usuario.Id,
                usuario.Rol == Rerum.Domain.Enums.RolUsuario.Admin, 8, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new InicioIndicadoresDto(resultado.Desde, resultado.Hasta,
                resultado.ActivosDisponibles, resultado.ActivosPrestados, resultado.ActivosNoDisponibles,
                resultado.TotalActivos, resultado.ConsumiblesRegistrados, resultado.ProductosBajoMinimo,
                resultado.ProductosAgotados, resultado.PrestamosAtrasados, resultado.ProductosCaducados,
                resultado.ProductosPorCaducar, resultado.SolicitudesPendientes, resultado.InconsistenciasTalla,
                resultado.Actividad.Select(item => new PuntoActividadDto(item.Fecha, item.Prestamos, item.Devoluciones)).ToArray(),
                resultado.AlertasStock.Select(item => new AlertaStockDto(item.Codigo, item.Nombre, item.Actual,
                    item.Minimo, item.Unidad, item.Estado, item.Imagen, item.IdCategoria, item.Categoria)).ToArray(),
                resultado.ActividadReciente.Select(item => new ActividadRecienteDto(item.Tipo, item.Descripcion,
                    item.Fecha, item.Responsable)).ToArray(),
                resultado.AlertasCaducidad.Select(item => new AlertaCaducidadDto(item.Codigo, item.Nombre,
                    item.Caducidad, item.Estado)).ToArray(),
                resultado.DiferenciasInventario.Select(item => new DiferenciaInventarioDto(item.Codigo, item.Nombre,
                    item.StockGeneral, item.SumaTallas, item.Diferencia)).ToArray()));
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Filtro inválido", detail: ex.Message);
        }
    }

    private static async Task<IResult> ObtenerAlertasStockAsync(IIndicadoresService servicio,
        IContextoUsuario identidad, ZonaHorariaRerum zona, TimeProvider reloj, CancellationToken cancellationToken)
    {
        if (identidad.Usuario is not { Activo: true } usuario)
        {
            return Results.Unauthorized();
        }

        DateOnly hoy = DateOnly.FromDateTime(zona.ALocal(reloj.GetUtcNow()).DateTime);
        try
        {
            var resultado = await servicio.ObtenerInicioAsync(hoy, hoy, usuario.Id,
                usuario.Rol == Rerum.Domain.Enums.RolUsuario.Admin, null, cancellationToken).ConfigureAwait(false);
            return Results.Ok(resultado.AlertasStock.Select(item => new AlertaStockDto(item.Codigo, item.Nombre,
                item.Actual, item.Minimo, item.Unidad, item.Estado, item.Imagen, item.IdCategoria, item.Categoria)).ToArray());
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Filtro inválido", detail: ex.Message);
        }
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
            IReadOnlyList<IReadOnlyList<object?>> valores =
            [
                (IReadOnlyList<object?>)["Productos habilitados (no dados de baja)", resumen.ProductosActivos],
                (IReadOnlyList<object?>)["Productos bajo mínimo", resumen.ProductosBajoMinimo],
                (IReadOnlyList<object?>)["Usuarios activos", resumen.UsuariosActivos],
                (IReadOnlyList<object?>)["Trabajadores activos", resumen.TrabajadoresActivos],
                (IReadOnlyList<object?>)["Préstamos registrados en período", resumen.PrestamosEnPeriodo],
                (IReadOnlyList<object?>)["Préstamos aprobados en período", resumen.PrestamosAprobadosEnPeriodo],
                (IReadOnlyList<object?>)["Devoluciones en período", resumen.DevolucionesEnPeriodo],
                (IReadOnlyList<object?>)["Préstamos pendientes", resumen.PrestamosPendientes],
                (IReadOnlyList<object?>)["Préstamos vencidos", resumen.PrestamosAtrasados],
                (IReadOnlyList<object?>)["Bajas en período", resumen.BajasEnPeriodo],
                (IReadOnlyList<object?>)["Bajas físicas", resumen.BajasFisicas],
                (IReadOnlyList<object?>)["Bajas lógicas", resumen.BajasLogicas],
                (IReadOnlyList<object?>)["Bajas pendientes", resumen.BajasPendientes]
            ];
            byte[] archivo = exportador.ExportarTablaConTipos("ResumenIndicadores", ["Indicador", "Valor"], valores);
            string nombre = $"indicadores-{desde:yyyyMMdd}-{hasta:yyyyMMdd}.xlsx";
            return Results.File(archivo,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", nombre);
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Filtro inválido", detail: ex.Message);
        }
    }

    private static async Task<IResult> ObtenerReportesAsync(DateOnly desde, DateOnly hasta,
        IIndicadoresService servicio, CancellationToken cancellationToken)
    {
        try
        {
            ReportesIndicadores resultado = await servicio.ObtenerReportesAsync(desde, hasta, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(Mapear(resultado));
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Filtro inválido", detail: ex.Message);
        }
    }

    private static async Task<IResult> ExportarReporteAsync(string tipo, DateOnly desde, DateOnly hasta,
        IIndicadoresService servicio, IExportadorExcel exportador, CancellationToken cancellationToken)
    {
        try
        {
            ReportesIndicadores resultado = await servicio.ObtenerReportesAsync(desde, hasta, cancellationToken)
                .ConfigureAwait(false);
            (string nombre, IReadOnlyList<ValorIndicador> filas) = tipo.ToLowerInvariant() switch
            {
                "inventario" => ("Inventario", resultado.Inventario),
                "categorias" => ("Categorías", resultado.InventarioPorCategoria),
                "consumo-producto" => ("ConsumoProducto", resultado.ConsumoPorProducto),
                "consumo-trabajador" => ("ConsumoTrabajador", resultado.ConsumoPorTrabajador),
                "consumo-area" => ("ConsumoAreaActual", resultado.ConsumoPorAreaActual),
                "compras-proveedor" => ("ComprasProveedor", resultado.ComprasPorProveedor),
                "compras-periodo" => ("ComprasPeriodo", resultado.ComprasPorPeriodo),
                "prestamos" => ("PrestamosPeriodo", resultado.PrestamosPorPeriodo),
                "devoluciones" => ("DevolucionesPeriodo", resultado.DevolucionesPorPeriodo),
                "bajas" => ("Bajas", resultado.BajasPorTipo),
                _ => (string.Empty, [])
            };
            if (nombre.Length == 0)
            {
                return Results.NotFound();
            }

            IReadOnlyList<IReadOnlyList<object?>> valores = filas.Select(fila =>
                (IReadOnlyList<object?>)[fila.Etiqueta, fila.Valor, fila.Unidad ?? string.Empty, fila.Conteo]).ToArray();
            byte[] archivo = exportador.ExportarTablaConTipos(nombre, ["Concepto", "Valor", "Unidad", "Registros"], valores);
            return Results.File(archivo, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{tipo}-{desde:yyyyMMdd}-{hasta:yyyyMMdd}.xlsx");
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

    private static ReportesIndicadoresDto Mapear(ReportesIndicadores resultado)
    {
        static IReadOnlyList<ValorIndicadorDto> Convertir(IReadOnlyList<ValorIndicador> valores)
            => valores.Select(item => new ValorIndicadorDto(item.Etiqueta, item.Valor, item.Unidad, item.Conteo)).ToArray();
        return new(resultado.Desde, resultado.Hasta, Convertir(resultado.Inventario),
            Convertir(resultado.InventarioPorCategoria), Convertir(resultado.ConsumoPorProducto),
            Convertir(resultado.ConsumoPorTrabajador), Convertir(resultado.ConsumoPorAreaActual),
            Convertir(resultado.ComprasPorProveedor), Convertir(resultado.ComprasPorPeriodo),
            Convertir(resultado.PrestamosPorPeriodo), Convertir(resultado.DevolucionesPorPeriodo),
            Convertir(resultado.BajasPorTipo));
    }
}
