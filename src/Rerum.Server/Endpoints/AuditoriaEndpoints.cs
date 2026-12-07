using System.Globalization;
using Rerum.Application.Auditorias;
using Rerum.Contracts.Comun;
using Rerum.Server.Autorizacion;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

public static class AuditoriaEndpoints
{
    public static void MapAuditoriaEndpoints(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup("/auditoria").RequireAuthorization(PoliticasRerum.PuedeConsultarAuditoria);
        grupo.MapGet("", ListarAsync);
        grupo.MapGet("/{id:long}", ObtenerAsync);
    }

    private static async Task<IResult> ListarAsync(HttpContext contexto, CancellationToken cancellationToken)
    {
        var query = contexto.Request.Query;
        var errores = new Dictionary<string, string[]>();
        int? pagina = LeerNumero("pagina", 100_000);
        int? tamano = LeerNumero("tamanoPagina", SolicitudPaginacion.TamanoMaximo);
        int? actor = LeerNumero("actor", int.MaxValue);
        string? usuarioActor = null;
        if (query.TryGetValue("usuarioActor", out var valorUsuario))
        {
            usuarioActor = valorUsuario.Count == 1 ? valorUsuario[0]?.Trim() : null;
            if (usuarioActor is not { Length: > 0 and <= 50 } || usuarioActor.Any(char.IsControl))
            {
                errores["usuarioActor"] = ["Indica un nombre de usuario de hasta 50 caracteres."];
            }
        }

        var desde = LeerFecha("desde");
        var hasta = LeerFecha("hasta");
        string? accion = LeerFiltro("accion");
        string? entidad = LeerFiltro("entidad");
        if (desde > hasta)
        {
            errores["hasta"] = ["La fecha final debe ser igual o posterior a la inicial."];
        }

        if (errores.Count > 0)
        {
            return ErrorApi.Resultado(400, "datos_invalidos", "Revisa los filtros de auditoría.", errores);
        }

        var consulta = contexto.RequestServices.GetService<IConsultaAuditoria>();
        if (consulta is null)
        {
            return ErrorApi.Estado(503);
        }

        var filtro = new FiltroAuditoria(desde, hasta, actor, accion, entidad, pagina ?? 1, tamano ?? 20, usuarioActor);
        var (registros, total) = await consulta.ListarAsync(filtro, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new RespuestaPaginada<AuditoriaDto>
        {
            Elementos = registros.Select(Mapear).ToArray(),
            Total = total,
            Pagina = filtro.Pagina,
            TamanoPagina = filtro.Tamano
        });

        int? LeerNumero(string nombre, int maximo)
        {
            if (!query.TryGetValue(nombre, out var valor))
            {
                return null;
            }

            if (valor.Count == 1 && int.TryParse(valor[0], NumberStyles.None, CultureInfo.InvariantCulture, out int numero)
                && numero > 0 && numero <= maximo)
            {
                return numero;
            }

            errores[nombre] = [$"Indica un entero entre 1 y {maximo}."];
            return null;
        }

        DateTimeOffset? LeerFecha(string nombre)
        {
            if (!query.TryGetValue(nombre, out var valor))
            {
                return null;
            }

            if (valor.Count == 1 && valor[0] is { } texto && texto.Contains('T') &&
                DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var fecha))
            {
                return fecha.ToUniversalTime();
            }

            errores[nombre] = ["Indica una fecha y hora ISO 8601."];
            return null;
        }

        string? LeerFiltro(string nombre)
        {
            if (!query.TryGetValue(nombre, out var valor))
            {
                return null;
            }

            string? texto = valor.Count == 1 ? valor[0]?.Trim() : null;
            if (texto is { Length: > 0 and <= 50 } && texto.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            {
                return texto.ToUpperInvariant();
            }

            errores[nombre] = ["Usa hasta 50 letras, números o guiones bajos."];
            return null;
        }
    }

    private static async Task<IResult> ObtenerAsync(long id, HttpContext contexto, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return ErrorApi.Resultado(400, "datos_invalidos", "El identificador debe ser positivo.",
            new Dictionary<string, string[]> { ["id"] = ["Indica un identificador positivo."] });
        }

        var consulta = contexto.RequestServices.GetService<IConsultaAuditoria>();
        if (consulta is null)
        {
            return ErrorApi.Estado(503);
        }

        var detalle = await consulta.ObtenerDetalleAsync(id, cancellationToken).ConfigureAwait(false);
        return detalle is null ? ErrorApi.Estado(404)
            : Results.Ok(new DetalleAuditoriaDto(Mapear(detalle.Registro), detalle.Antes, detalle.Despues));
    }

    private static AuditoriaDto Mapear(RegistroAuditoria registro)
        => new(registro.Id, registro.Actor, registro.Accion, registro.Entidad,
            registro.IdEntidad is { } valor && valor.Split('|').All(parte =>
                long.TryParse(parte, CultureInfo.InvariantCulture, out _) || Guid.TryParseExact(parte, "D", out _)) ? valor : null,
            registro.FechaHora, registro.UsuarioActor, registro.CuentaAfectada, registro.UsuarioAfectado,
            registro.EsIntentoSinSesion ? "sin_autenticacion" : registro.Actor.HasValue ? "autenticado"
                : registro.Accion is "CREAR" or "ACTUALIZAR" or "ELIMINAR" ? "sistema" : "sin_autenticacion");
}
