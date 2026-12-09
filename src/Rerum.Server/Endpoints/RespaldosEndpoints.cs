using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Application.Respaldos;
using Rerum.Application.Seguridad;
using Rerum.Contracts.Respaldos;
using Rerum.Server.Autorizacion;
using Rerum.Server.Configuration;

namespace Rerum.Server.Endpoints;

public static class RespaldosEndpoints
{
    public static IEndpointRouteBuilder MapRespaldosEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/respaldos")
            .RequireAuthorization(PoliticasRerum.PuedeConsultarAuditoria);

        grupo.MapGet("", ListarAsync);
        grupo.MapGet("/diagnostico", DiagnosticarAsync);
        grupo.MapPost("", GenerarAsync).WithMetadata(new CapturaExclusiva())
            .RequireAuthorization(PoliticasRerum.PuedeGestionarRespaldos);
        grupo.MapPost("/integral", GenerarIntegralAsync).WithMetadata(new CapturaExclusiva())
            .RequireAuthorization(PoliticasRerum.PuedeGestionarRespaldos);
        grupo.MapPost("/{id:int}/verificar", VerificarAsync).RequireAuthorization(PoliticasRerum.PuedeGestionarRespaldos);
        grupo.MapPost("/{id:int}/restaurar-prueba", RestaurarEnPruebaAsync)
            .RequireAuthorization(PoliticasRerum.PuedeGestionarRespaldos);
        grupo.MapPost("/{id:int}/restaurar", RestauracionBloqueada).RequireAuthorization(PoliticasRerum.PuedeGestionarRespaldos);
        grupo.MapGet("/politica", (HttpContext http) =>
        {
            if (http.RequestServices.GetRequiredService<IContextoUsuario>().Usuario is not { EsPresidente: true })
            {
                return Results.Forbid();
            }

            var opciones = http.RequestServices.GetRequiredService<RespaldosOptions>();
            return Results.Ok(new PoliticaRespaldoDto(opciones.HoraProgramada, opciones.RetencionDias,
                !string.IsNullOrWhiteSpace(opciones.CarpetaSecundariaProtegida), opciones.HabilitarEnsayoAislado));
        });

        return rutas;
    }

    private static async Task<IResult> DiagnosticarAsync(HttpContext http, CancellationToken ct)
    {
        var servicios = http.RequestServices;
        var respaldos = await servicios.GetRequiredService<IRespaldosService>().ListarAsync(ct).ConfigureAwait(false);
        string carpeta = servicios.GetRequiredService<RutasAlmacenamiento>().Respaldos;
        var nombres = respaldos.Select(item => item.NombreArchivo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] huerfanos = Directory.EnumerateFiles(carpeta, "respaldo*")
            .Select(Path.GetFileName).OfType<string>()
            .Where(nombre => (nombre.EndsWith(".dump", StringComparison.OrdinalIgnoreCase)
                || nombre.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) && !nombres.Contains(nombre))
            .Order(StringComparer.Ordinal).ToArray();
        int dias = servicios.GetRequiredService<RespaldosOptions>().RetencionDias;
        DateTimeOffset ahora = servicios.GetRequiredService<TimeProvider>().GetUtcNow();
        string[] candidatos = SeleccionarCandidatos(respaldos, ahora, dias);
        return Results.Ok(new DiagnosticoRespaldosDto(huerfanos,
            respaldos.Where(item => !item.Disponible).Select(item => item.NombreArchivo).ToArray(), candidatos));
    }

    public static string[] SeleccionarCandidatos(IEnumerable<RespaldoResultado> respaldos, DateTimeOffset ahora, int dias)
    {
        if (dias is < 1 or > 36500)
        {
            return [];
        }

        // Sólo simulación. Verificado refleja la última comprobación registrada.
        return respaldos.Where(item => item.Disponible && item.Verificado
                && item.NombreArchivo.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.FechaHora).ThenByDescending(item => item.Numero)
            .Skip(1).Where(item => item.FechaHora < ahora.AddDays(-dias))
            .Select(item => item.NombreArchivo).ToArray();
    }

    private static async Task<IResult> GenerarIntegralAsync(HttpContext http, CancellationToken ct)
    {
        var servicio = http.RequestServices.GetRequiredService<RespaldosService>();
        try
        {
            RespaldoResultado respaldo = await servicio.GenerarIntegralAsync(ct).ConfigureAwait(false);
            return Results.Created($"/respaldos/{respaldo.Id}", Mapear(respaldo));
        }
        catch (ConflictoOperacionException ex)
        {
            return ErroresOperaciones.Error(409, ex.Codigo ?? "respaldo_generacion", ex.Message);
        }
    }

    private static async Task<IResult> ListarAsync(
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<RespaldoResultado> respaldos = await servicio.ListarAsync(cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(respaldos.Select(Mapear).ToArray());
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> GenerarAsync(
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            RespaldoResultado respaldo = await servicio.GenerarAsync(cancellationToken).ConfigureAwait(false);
            return Results.Created($"/respaldos/{respaldo.Id}", Mapear(respaldo));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> VerificarAsync(
        int id,
        IRespaldosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            VerificacionRespaldoResultado resultado = await servicio.VerificarAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new VerificacionRespaldoDto
            {
                Respaldo = Mapear(resultado.Respaldo),
                Valido = resultado.Valido,
                Mensaje = resultado.Mensaje
            });
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static IResult RestauracionBloqueada()
        => ErroresOperaciones.Error(StatusCodes.Status403Forbidden, "restauracion_deshabilitada",
            "La restauración requiere un procedimiento de mantenimiento autorizado.");

    private static async Task<IResult> RestaurarEnPruebaAsync(
        int id, HttpContext http,
        CancellationToken cancellationToken)
    {
        var opciones = http.RequestServices.GetService<RespaldosOptions>();
        if (opciones?.HabilitarEnsayoAislado != true)
        {
            return Results.Conflict(new ResultadoRestauracionPrueba(false, "", 0, "No configurado"));
        }

        var identidad = http.RequestServices.GetRequiredService<IContextoUsuario>();
        if (identidad.Usuario is not { Activo: true, EsPresidente: true, SoloLectura: false, DebeCambiarPassword: false } actor)
        {
            return ErroresOperaciones.Error(403, "acceso_denegado", "El ensayo requiere una cuenta presidencial habilitada.");
        }

        if (!http.Request.HasJsonContentType() || http.Request.ContentLength > 4096)
        {
            return ErroresOperaciones.Error(400, "confirmacion_requerida", "Confirme su contraseña presidencial.");
        }

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limite)
        {
            limite.MaxRequestBodySize = 4096;
        }

        try
        {
            var solicitud = await http.Request.ReadFromJsonAsync<RestaurarRespaldoRequest>(cancellationToken)
                .ConfigureAwait(false);
            var passwords = http.RequestServices.GetRequiredService<IServicioPassword>();
            if (!passwords.Verificar(solicitud?.Confirmacion, actor.PasswordHash).EsValida)
            {
                return ErroresOperaciones.Error(409, "confirmacion_fallida", "La contraseña de confirmación es incorrecta.");
            }

            var servicio = http.RequestServices.GetRequiredService<IRespaldosService>();
            ResultadoRestauracionPrueba resultado = await servicio
                .RestaurarEnPruebaAsync(id, cancellationToken).ConfigureAwait(false);
            return resultado.Exitoso ? Results.Ok(resultado)
                : ErroresOperaciones.Error(409, "ensayo_fallido",
                    string.IsNullOrEmpty(resultado.BaseDatos) ? resultado.Mensaje : $"{resultado.Mensaje} Base: {resultado.BaseDatos}");
        }
        catch (JsonException)
        {
            return ErroresOperaciones.Error(400, "confirmacion_requerida", "Confirme su contraseña presidencial.");
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }


    private static RespaldoDto Mapear(RespaldoResultado respaldo) => new()
    {
        Id = respaldo.Id,
        Numero = respaldo.Numero,
        NombreArchivo = respaldo.NombreArchivo,
        FechaHora = respaldo.FechaHora,
        TamanoBytes = respaldo.TamanoBytes,
        IdAdmin = respaldo.IdAdmin,
        Admin = respaldo.Admin,
        Verificado = respaldo.Verificado,
        Disponible = respaldo.Disponible
    };
}
