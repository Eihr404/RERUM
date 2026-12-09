using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Rerum.Application.Configuration;
using Rerum.Application.Importaciones;
using Rerum.Contracts.Importaciones;
using Rerum.Infrastructure.Importaciones;
using Rerum.Server.Autorizacion;

namespace Rerum.Server.Endpoints;

public static class ImportacionEndpoints
{
    private const long TamanoMaximoBytes = 10 * 1024 * 1024;

    public static IEndpointRouteBuilder MapImportacionEndpoints(this IEndpointRouteBuilder rutas)
    {
        ArgumentNullException.ThrowIfNull(rutas);

        RouteGroupBuilder grupo = rutas.MapGroup("/importacion")
            .RequireAuthorization(PoliticasRerum.PuedeImportar);

        grupo.MapPost("/preview", PrevisualizarAsync)
            .DisableAntiforgery();
        grupo.MapPost("/confirmar", ConfirmarAsync)
            .DisableAntiforgery();
        grupo.MapGet("/historial", HistorialAsync);
        grupo.MapGet("/plantilla", ([FromServices] ImportacionOptions opciones) =>
            Results.Ok(new PlantillaImportacionDto(PlantillaInventarioExcel.Generar(opciones.Hoja))));

        return rutas;
    }

    private static async Task<IResult> PrevisualizarAsync(
        IFormFile? archivo,
        IImportacionService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IResult? invalido = ValidarArchivo(archivo);
            if (invalido is not null)
            {
                return invalido;
            }

            await using Stream contenido = archivo!.OpenReadStream();
            ResultadoImportacion resultado = await servicio
                .PrevisualizarAsync(contenido, archivo.FileName, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(Mapear(resultado));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
        catch (InvalidDataException)
        {
            return ErroresOperaciones.Error(StatusCodes.Status400BadRequest, "archivo_invalido",
                "El archivo está dañado o no contiene un libro Excel .xlsx válido.");
        }
    }

    private static async Task<IResult> ConfirmarAsync(
        IFormFile? archivo,
        IImportacionService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IResult? invalido = ValidarArchivo(archivo);
            if (invalido is not null)
            {
                return invalido;
            }

            await using Stream contenido = archivo!.OpenReadStream();
            ResultadoImportacion resultado = await servicio
                .ConfirmarAsync(contenido, archivo.FileName, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(Mapear(resultado));
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
        catch (InvalidDataException)
        {
            return ErroresOperaciones.Error(StatusCodes.Status400BadRequest, "archivo_invalido",
                "El archivo está dañado o no contiene un libro Excel .xlsx válido.");
        }
    }

    private static async Task<IResult> HistorialAsync(
        IImportacionService servicio,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<ResultadoImportacion> historial = await servicio.HistorialAsync(cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(historial.Select(resultado => Mapear(resultado).Importacion).ToArray());
        }
        catch (Exception ex) when (ErroresOperaciones.Traducir(ex) is { } error)
        {
            return error;
        }
    }

    private static IResult? ValidarArchivo(IFormFile? archivo)
    {
        if (archivo is null || archivo.Length == 0)
        {
            return ErroresOperaciones.Error(
                StatusCodes.Status400BadRequest,
                "archivo_requerido",
                "Adjunte el archivo .xlsx en el campo 'archivo'.");
        }

        if (archivo.Length > TamanoMaximoBytes)
        {
            return ErroresOperaciones.Error(
                StatusCodes.Status400BadRequest,
                "archivo_grande",
                "El archivo supera el máximo de 10 MB.");
        }

        if (!string.Equals(Path.GetExtension(archivo.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return ErroresOperaciones.Error(StatusCodes.Status400BadRequest, "formato_no_admitido",
                "El archivo debe tener extensión .xlsx.");
        }

        return null;
    }

    private static ResultadoImportacionDto Mapear(ResultadoImportacion resultado) => new()
    {
        Importacion = new ImportacionDto
        {
            Id = resultado.Id,
            NombreArchivo = resultado.NombreArchivo,
            FechaHora = resultado.FechaHora,
            IdAdmin = resultado.IdAdmin,
            Admin = resultado.Admin,
            FilasTotales = resultado.FilasTotales,
            FilasOk = resultado.FilasOk,
            FilasError = resultado.FilasError,
            Estado = resultado.Estado,
            Errores = resultado.Errores
                .Select(error => new ErrorImportacionDto
                {
                    Fila = error.Fila,
                    Columna = error.Columna,
                    Mensaje = error.Mensaje,
                    Valor = error.Valor
                })
                .ToArray()
        },
        Advertencias = resultado.Advertencias,
        FilasValidas = resultado.FilasValidas
            .Select(fila => new FilaImportableDto(fila.Fila, fila.Codigo, fila.Descripcion, fila.Area)).ToArray()
    };
}
