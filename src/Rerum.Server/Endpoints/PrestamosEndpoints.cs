using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Prestamos;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Documentos;
using Rerum.Contracts.Prestamos;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

public static class PrestamosEndpoints
{
    private static readonly AuthorizationPolicy PoliticaLectura = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireRole("r_admin", "r_asistente")
        .Build();

    public static IEndpointRouteBuilder MapPrestamosEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/prestamos");

        grupo.MapGet("", ListarAsync)
            .RequireAuthorization(PoliticaLectura);
        grupo.MapGet("/{id:int}", ObtenerAsync)
            .RequireAuthorization(PoliticaLectura)
            .WithName("ObtenerPrestamo");
        grupo.MapPost("", CrearAsync)
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(15 * 1024 * 1024))
            .RequireAuthorization(PoliticasRerum.PuedeSolicitarOperacion);
        grupo.MapPost("/{id:int}/aprobar", AprobarAsync)
            .RequireAuthorization(PoliticasRerum.PuedeAprobar);
        grupo.MapPost("/{id:int}/rechazar", RechazarAsync)
            .RequireAuthorization(PoliticasRerum.PuedeAprobar);
        grupo.MapPost("/{id:int}/devolver", DevolverAsync)
            .RequireAuthorization(PoliticasRerum.PuedeSolicitarOperacion);
        grupo.MapGet("/{id:int}/documentos", ListarDocumentosAsync)
            .RequireAuthorization(PoliticaLectura);
        grupo.MapPost("/{id:int}/documentos", AgregarDocumentoAsync)
            .RequireAuthorization(PoliticasRerum.PuedeSolicitarOperacion);
        grupo.MapPut("/{id:int}/documentos/{idDocumento:int}", ActualizarDocumentoAsync)
            .RequireAuthorization(PoliticasRerum.PuedeSolicitarOperacion);
        grupo.MapPost("/{id:int}/documentos/verificar", VerificarDocumentosAsync)
            .RequireAuthorization(PoliticasRerum.PuedeSolicitarOperacion);

        RouteGroupBuilder configuracion = rutas.MapGroup("/configuracion");

        configuracion.MapGet("/hora-limite-prestamo", ObtenerHoraLimiteAsync)
            .RequireAuthorization(PoliticaLectura);
        configuracion.MapPut("/hora-limite-prestamo", CambiarHoraLimiteAsync)
            .RequireAuthorization(PoliticasRerum.PuedeCambiarHoraLimite);

        return rutas;
    }

    private static async Task<IResult> ListarAsync(
        string? estado,
        string? estadoAprobacion,
        int? idTrabajador,
        string? codigo,
        DateOnly? desde,
        DateOnly? hasta,
        int? idCategoria,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<PrestamoResultado> resultado = await servicio.ListarAsync(
                new FiltroPrestamos(estado, estadoAprobacion, idTrabajador, codigo, desde, hasta, idCategoria),
                cancellationToken).ConfigureAwait(false);
            return Results.Ok(resultado.Select(Mapear).ToArray());
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            PrestamoResultado prestamo = await servicio.ObtenerAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Mapear(prestamo));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> CrearAsync(
        CrearPrestamoRequest solicitud,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            if (solicitud.Detalles is null || solicitud.Detalles.Any(item => item is null))
            {
                throw new ArgumentException("Seleccione activos válidos.");
            }

            PrestamoResultado creado = await servicio.CrearAsync(
                new SolicitudPrestamo(
                    solicitud.IdTrabajador,
                    solicitud.FechaHoraLimite,
                    solicitud.Detalles.Select(detalle => detalle.CodigoBarras).ToArray(), solicitud.AutorizarAhora,
                    solicitud.Archivo is { } archivo ? new Rerum.Application.Operaciones.ArchivoDocumental(archivo.Nombre, archivo.Contenido, archivo.IdCarga) : null),
                cancellationToken).ConfigureAwait(false);
            return Results.CreatedAtRoute("ObtenerPrestamo", new { id = creado.Id }, Mapear(creado));
        }
        catch (Rerum.Application.Catalogos.CampoCatalogoInvalidoException error)
        {
            return Rerum.Server.Errores.ErrorApi.Resultado(StatusCodes.Status400BadRequest, "datos_invalidos", error.Message,
                new Dictionary<string, string[]> { [error.Campo] = [error.Message] });
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> AprobarAsync(
        int id,
        IAprobacionesService aprobaciones,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            await aprobaciones.ResolverAsync(TipoSolicitudAprobacion.Prestamo, id, true, null, cancellationToken)
                .ConfigureAwait(false);
            PrestamoResultado prestamo = await servicio.ObtenerAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Mapear(prestamo));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> RechazarAsync(
        int id,
        MotivoRechazoRequest? solicitud,
        IAprobacionesService aprobaciones,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            await aprobaciones.ResolverAsync(
                    TipoSolicitudAprobacion.Prestamo,
                    id,
                    false,
                    solicitud?.Motivo,
                    cancellationToken)
                .ConfigureAwait(false);
            PrestamoResultado prestamo = await servicio.ObtenerAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Mapear(prestamo));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> DevolverAsync(
        int id,
        DevolucionPrestamoRequest? solicitud,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            PrestamoResultado prestamo = await servicio.DevolverAsync(id, solicitud?.FechaHora, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(Mapear(prestamo));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ListarDocumentosAsync(
        int id,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<DocumentoResultado> documentos = await servicio.ListarDocumentosAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(documentos.Select(MapearDocumento).ToArray());
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> AgregarDocumentoAsync(
        int id,
        CrearDocumentoRequest solicitud,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            DocumentoResultado documento = await servicio.AgregarDocumentoAsync(
                id,
                new SolicitudDocumentoPrestamo(solicitud.NombreArchivo, solicitud.Ruta, solicitud.Descripcion),
                cancellationToken).ConfigureAwait(false);
            return Results.Created($"/prestamos/{id}/documentos", MapearDocumento(documento));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ActualizarDocumentoAsync(
        int id,
        int idDocumento,
        ActualizarRutaDocumentoRequest solicitud,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            DocumentoResultado documento = await servicio.ActualizarDocumentoAsync(
                id,
                idDocumento,
                new SolicitudDocumentoPrestamo(solicitud.NombreArchivo, solicitud.Ruta, null),
                cancellationToken).ConfigureAwait(false);
            return Results.Ok(MapearDocumento(documento));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> VerificarDocumentosAsync(
        int id,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<DocumentoResultado> documentos = await servicio.VerificarDocumentosAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(documentos.Select(MapearDocumento).ToArray());
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> ObtenerHoraLimiteAsync(
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            string hora = await servicio.ObtenerHoraLimiteAsync(cancellationToken).ConfigureAwait(false);
            return Results.Ok(new HoraLimitePrestamoDto { Hora = hora });
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static async Task<IResult> CambiarHoraLimiteAsync(
        CambiarHoraLimitePrestamoRequest solicitud,
        IPrestamosService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            string hora = await servicio.CambiarHoraLimiteAsync(solicitud.Hora, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new HoraLimitePrestamoDto { Hora = hora });
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static PrestamoDto Mapear(PrestamoResultado prestamo) => new()
    {
        Id = prestamo.Id,
        IdTrabajador = prestamo.IdTrabajador,
        Trabajador = prestamo.Trabajador,
        IdAdmin = prestamo.IdAdmin,
        Admin = prestamo.Admin,
        IdEstado = prestamo.IdEstado,
        EstadoPrestamo = prestamo.EstadoPrestamo,
        FechaHoraSalida = prestamo.FechaHoraSalida,
        FechaHoraLimite = prestamo.FechaHoraLimite,
        FechaHoraDevolucion = prestamo.FechaHoraDevolucion,
        IdAutoriza = prestamo.IdAutoriza,
        Autoriza = prestamo.Autoriza,
        EstadoAprobacion = prestamo.EstadoAprobacion,
        FechaHoraSolicitud = prestamo.FechaHoraSolicitud,
        FechaHoraAutorizacion = prestamo.FechaHoraAutorizacion,
        MotivoRechazo = prestamo.MotivoRechazo,
        EstaAtrasado = prestamo.EstaAtrasado,
        Detalles = prestamo.Detalles
            .Select(detalle => new DetallePrestamoDto
            {
                CodigoBarras = detalle.CodigoBarras,
                Producto = detalle.Producto,
                Cantidad = detalle.Cantidad
            })
            .ToArray()
    };

    private static DocumentoDto MapearDocumento(DocumentoResultado documento) => new()
    {
        Id = documento.Id,
        IdMovimiento = documento.IdMovimiento,
        IdPrestamo = documento.IdPrestamo,
        NombreArchivo = documento.NombreArchivo,
        Ruta = documento.Ruta,
        Estado = documento.Estado,
        FechaVerificacion = documento.FechaVerificacion,
        Descripcion = documento.Descripcion,
        FechaRegistro = documento.FechaRegistro,
        IdAdmin = documento.IdAdmin,
        Admin = documento.Admin
    };
}
