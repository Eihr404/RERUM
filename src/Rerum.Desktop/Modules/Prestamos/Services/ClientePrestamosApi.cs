using System.Globalization;
using System.Net.Http;
using Rerum.Contracts.Documentos;
using Rerum.Contracts.Prestamos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Prestamos.Services;

internal sealed class ClientePrestamosApi(ClienteModuloApi clienteModulo)
{

    public async Task<IReadOnlyList<PrestamoDto>> ListarAsync(
        Uri servidor, string token, string? estado, int? idTrabajador, string? codigo,
        DateOnly? desde, DateOnly? hasta, int? idCategoria, CancellationToken ct = default)
    {
        string[] parametros =
        [
            Parametro("estado", estado), Parametro("idTrabajador", idTrabajador?.ToString(CultureInfo.InvariantCulture)),
            Parametro("codigo", codigo), Parametro("desde", desde?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            Parametro("hasta", hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), Parametro("idCategoria", idCategoria?.ToString(CultureInfo.InvariantCulture))
        ];
        string query = string.Join('&', parametros.Where(p => p.Length > 0));
        return await EnviarAsync<PrestamoDto[]>(servidor, token, HttpMethod.Get,
            "/prestamos" + (query.Length == 0 ? string.Empty : "?" + query), null, ct).ConfigureAwait(false) ?? [];
    }

    public async Task<PrestamoDto> CrearAsync(Uri servidor, string token, CrearPrestamoRequest request, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            return await EnviarAsync<PrestamoDto>(servidor, token, HttpMethod.Post, "/prestamos", request, ct).ConfigureAwait(false);
        }
        catch (Exception error) when (error is OperationCanceledException
            or ApiClienteException { Codigo: "TiempoAgotado" or "Inaccesible" or "RespuestaInvalida" })
        {
            throw new ApiClienteException("No se confirmó el registro del préstamo. Consulte el historial antes de reintentar.", error);
        }
    }

    public Task<PrestamoDto> EjecutarAsync(Uri servidor, string token, int id, string accion, object? datos = null, CancellationToken ct = default)
        => EnviarAsync<PrestamoDto>(servidor, token, HttpMethod.Post, $"/prestamos/{id}/{accion}", datos, ct);

    public async Task<IReadOnlyList<DocumentoDto>> DocumentosAsync(Uri servidor, string token, int id, bool verificar, CancellationToken ct = default)
        => await EnviarAsync<DocumentoDto[]>(servidor, token, verificar ? HttpMethod.Post : HttpMethod.Get,
            $"/prestamos/{id}/documentos{(verificar ? "/verificar" : string.Empty)}", null, ct).ConfigureAwait(false) ?? [];

    public Task<DocumentoDto> GuardarDocumentoAsync(Uri servidor, string token, int id, CrearDocumentoRequest request, CancellationToken ct = default)
        => EnviarAsync<DocumentoDto>(servidor, token, HttpMethod.Post, $"/prestamos/{id}/documentos", request, ct);

    public Task<DocumentoDto> ActualizarDocumentoAsync(Uri servidor, string token, int id, int idDocumento, ActualizarRutaDocumentoRequest request, CancellationToken ct = default)
        => EnviarAsync<DocumentoDto>(servidor, token, HttpMethod.Put, $"/prestamos/{id}/documentos/{idDocumento}", request, ct);

    public Task<HoraLimitePrestamoDto> HoraAsync(Uri servidor, string token, CancellationToken ct = default)
        => EnviarAsync<HoraLimitePrestamoDto>(servidor, token, HttpMethod.Get, "/configuracion/hora-limite-prestamo", null, ct);

    public Task<HoraLimitePrestamoDto> CambiarHoraAsync(Uri servidor, string token, string hora, CancellationToken ct = default)
        => EnviarAsync<HoraLimitePrestamoDto>(servidor, token, HttpMethod.Put, "/configuracion/hora-limite-prestamo",
            new CambiarHoraLimitePrestamoRequest { Hora = hora }, ct);

    public Task<ArchivoDocumentoDto> DescargarAsync(Uri servidor, string token, int id, int documento, CancellationToken ct = default)
        => EnviarAsync<ArchivoDocumentoDto>(servidor, token, HttpMethod.Get, $"/prestamos/{id}/documentos/{documento}/contenido", null, ct);

    public Task<object> AdjuntarAsync(Uri servidor, string token, int id, ArchivoDocumentoDto archivo, CancellationToken ct = default)
        => EnviarAsync<object>(servidor, token, HttpMethod.Post, $"/prestamos/{id}/documentos/adjuntar", archivo, ct);

    private async Task<T> EnviarAsync<T>(Uri servidor, string token, HttpMethod metodo, string ruta, object? datos, CancellationToken ct)
        => await clienteModulo.EnviarAsync<T>(metodo, servidor, ruta, token, datos, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("El servidor devolvió una respuesta vacía.");

    private static string Parametro(string nombre, string? valor)
        => string.IsNullOrWhiteSpace(valor) ? string.Empty : $"{Uri.EscapeDataString(nombre)}={Uri.EscapeDataString(valor)}";
}
