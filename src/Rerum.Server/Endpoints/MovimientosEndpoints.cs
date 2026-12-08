using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Application.Movimientos;
using Rerum.Application.Operaciones;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Documentos;
using Rerum.Contracts.Movimientos;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Server.Autorizacion;
using Rerum.Server.Errores;

namespace Rerum.Server.Endpoints;

public static class MovimientosEndpoints
{
    public static IEndpointRouteBuilder MapMovimientosEndpoints(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup("/api/movimientos").RequireAuthorization();
        grupo.MapGet("", (string? buscar, string? tipo, string? estado, string? producto, int? trabajador,
            DateOnly? desde, DateOnly? hasta, int? pagina, int? tamanoPagina, MovimientosService servicio, CancellationToken ct)
            => EjecutarAsync(async () =>
            {
                int actual = Math.Clamp(pagina ?? 1, 1, 1_000_000);
                int tamano = Math.Clamp(tamanoPagina ?? 20, 1, 100);
                if (desde > hasta || hasta == DateOnly.MaxValue)
                {
                    throw new ArgumentException("El intervalo no es válido.");
                }

                var filtro = new FiltroMovimiento(0, buscar?.Trim(), ParsearTipo(tipo), ParsearEstado(estado),
                    producto?.Trim(), trabajador, Limite(desde), Limite(hasta?.AddDays(1)), actual, tamano);
                var (elementos, total) = await servicio.BuscarAsync(filtro, ct).ConfigureAwait(false);
                return Results.Ok(new RespuestaPaginada<MovimientoDto>
                {
                    Elementos = elementos.Select(Mapear).ToArray(),
                    Total = total,
                    Pagina = actual,
                    TamanoPagina = tamano
                });
            }));

        grupo.MapGet("/{id:int:min(1)}", (int id, MovimientosService servicio, CancellationToken ct) => EjecutarAsync(
            async () => Results.Ok(Mapear(await servicio.DetalleAsync(id, ct).ConfigureAwait(false)))));
        grupo.MapGet("/{id:int:min(1)}/documentos", (int id, MovimientosService servicio, CancellationToken ct) => EjecutarAsync(
            async () => Results.Ok((await servicio.DocumentosAsync(id, ct).ConfigureAwait(false)).Select(MapearDocumento).ToArray())));
        grupo.MapPost("/{id:int:min(1)}/documentos/{documento:int:min(1)}/verificar",
            (int id, int documento, MovimientosService servicio, CancellationToken ct) => EjecutarAsync(async () =>
                Results.Ok(MapearDocumento(await servicio.ActualizarDocumentoAsync(id, documento, null, ct).ConfigureAwait(false)))))
            .RequireAuthorization(PoliticasRerum.PuedeAprobar);
        grupo.MapPut("/{id:int:min(1)}/documentos/{documento:int:min(1)}",
            (int id, int documento, ActualizarRutaDocumentoRequest solicitud, MovimientosService servicio, CancellationToken ct)
                => EjecutarAsync(async () => Results.Ok(MapearDocumento(await servicio.ActualizarDocumentoAsync(
                    id, documento, solicitud.Ruta ?? "", ct).ConfigureAwait(false)))))
            .RequireAuthorization(PoliticasRerum.PuedeAprobar);
        grupo.MapPost("", (CrearMovimientoRequest solicitud, MovimientosService servicio, CancellationToken ct) => EjecutarAsync(async () =>
        {
            if (solicitud.Detalles is null || solicitud.Detalles.Count is < 1 or > 50
                || solicitud.Detalles.Any(item => item is null || item.Tallas is null
                    || item.Tallas.Count > 100 || item.Tallas.Any(talla => talla is null)))
            {
                throw new ArgumentException("Ingrese detalles válidos.");
            }

            var tipo = ParsearTipo(solicitud.Tipo) ?? throw new ArgumentException("Seleccione un tipo.");
            var lineas = solicitud.Detalles.Select(item => new LineaMovimiento(item.CodigoBarras, item.Cantidad,
                item.Tallas.Select(talla => new CantidadPorTalla(talla.IdTalla, talla.Cantidad)).ToArray())).ToArray();
            var creado = await servicio.RegistrarAsync(solicitud.IdTrabajador, tipo, lineas, solicitud.RutaDocumento, ct,
                solicitud.Archivo is { } archivo ? new ArchivoDocumental(archivo.Nombre, archivo.Contenido, archivo.IdCarga) : null, solicitud.AutorizarAhora)
                .ConfigureAwait(false);
            return Results.Created($"/api/movimientos/{creado.Id}", Mapear(creado));
        })).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(15 * 1024 * 1024))
            .RequireAuthorization(PoliticasRerum.PuedeSolicitarOperacion);
        return rutas;
    }

    private static DateTimeOffset? Limite(DateOnly? dia) => dia is { } fecha
        ? new DateTimeOffset(fecha.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-5)).ToUniversalTime() : null;

    private static TipoMovimiento? ParsearTipo(string? tipo) => tipo?.Trim().ToUpperInvariant() switch
    {
        null or "" => null,
        "SALIDA" => TipoMovimiento.Salida,
        "REPOSICION" => TipoMovimiento.Reposicion,
        _ => throw new ArgumentException("Seleccione un tipo válido.")
    };

    private static EstadoAprobacion? ParsearEstado(string? estado) => estado?.Trim().ToUpperInvariant() switch
    {
        null or "" => null,
        "PENDIENTE" => EstadoAprobacion.Pendiente,
        "APROBADA" => EstadoAprobacion.Aprobada,
        "RECHAZADA" => EstadoAprobacion.Rechazada,
        _ => throw new ArgumentException("Seleccione un estado válido.")
    };

    private static MovimientoDto Mapear(Movimiento item) => new()
    {
        Id = item.Id,
        IdAdmin = item.IdAdmin,
        Admin = item.Admin?.Username ?? "",
        IdTrabajador = item.IdTrabajador,
        Trabajador = item.Trabajador?.Nombres ?? "",
        Tipo = item.Tipo.ACodigo(),
        Cantidad = item.Cantidad,
        FechaHora = item.FechaHora,
        IdAutoriza = item.IdAutoriza,
        Autoriza = item.Autoriza?.Username,
        EstadoAprobacion = item.EstadoAprobacion.ACodigo(),
        FechaHoraSolicitud = item.FechaHoraSolicitud,
        FechaHoraAutorizacion = item.FechaHoraAutorizacion,
        MotivoRechazo = item.MotivoRechazo,
        Detalles = item.Detalles.Select(linea => new DetalleMovimientoDto
        {
            CodigoBarras = linea.CodigoBarras,
            Producto = linea.Producto?.Nombre ?? "",
            Cantidad = linea.Cantidad
        }).ToArray()
    };

    private static DocumentoDto MapearDocumento(Documento item) => new()
    {
        Id = item.Id,
        IdMovimiento = item.IdMovimiento,
        NombreArchivo = item.NombreArchivo,
        Ruta = item.Ruta.Valor,
        Estado = item.Estado.ACodigo(),
        FechaVerificacion = item.FechaVerificacion,
        FechaRegistro = item.FechaRegistro
    };

    private static async Task<IResult> EjecutarAsync(Func<Task<IResult>> accion)
    {
        try
        {
            return await accion().ConfigureAwait(false);
        }
        catch (CampoCatalogoInvalidoException error)
        {
            return ErrorApi.Resultado(StatusCodes.Status400BadRequest, "datos_invalidos", error.Message,
                new Dictionary<string, string[]> { [error.Campo] = [error.Message] });
        }
        catch (Exception error) when (ErroresOperaciones.Traducir(error) is not null)
        {
            return ErroresOperaciones.Traducir(error)!;
        }
    }
}
