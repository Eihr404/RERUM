using System.Globalization;
using System.Net.Http;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Comun;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal sealed class ClienteAdquisiciones(ContextoModulo contexto)
{
    public Task<RespuestaPaginada<ProveedorDto>> ProveedoresAsync(string buscar, int? area, int pagina, CancellationToken ct)
        => ObtenerAsync<RespuestaPaginada<ProveedorDto>>(string.Create(CultureInfo.InvariantCulture,
            $"/api/proveedores?buscar={Uri.EscapeDataString(buscar)}&pagina={pagina}")
            + (area is int id ? string.Create(CultureInfo.InvariantCulture, $"&idArea={id}") : ""), ct);

    public Task<IReadOnlyList<AreaProveedorDto>> AreasAsync(CancellationToken ct)
        => CatalogoAsync<AreaProveedorDto>("/api/proveedores/areas", ct);

    public Task<IReadOnlyList<MedidaDto>> MedidasAsync(CancellationToken ct)
        => CatalogoAsync<MedidaDto>("/api/catalogos/medidas", ct);

    public Task<IReadOnlyList<TallaDto>> TallasAsync(CancellationToken ct)
        => CatalogoAsync<TallaDto>("/api/catalogos/tallas", ct);

    public Task<ProveedorDto> GuardarProveedorAsync(int? id, GuardarProveedorRequest datos, CancellationToken ct)
        => GuardarAsync<ProveedorDto>(id is null ? HttpMethod.Post : HttpMethod.Put,
            id is null ? "/api/proveedores" : string.Create(CultureInfo.InvariantCulture, $"/api/proveedores/{id}"), datos, ct);

    public Task<AreaProveedorDto> GuardarAreaAsync(GuardarAreaRequest datos, CancellationToken ct)
        => GuardarAsync<AreaProveedorDto>(HttpMethod.Post, "/api/proveedores/areas", datos, ct);

    public Task<RespuestaPaginada<CompraDto>> ComprasAsync(int? proveedor, string estado, int? id,
        DateOnly? desde, DateOnly? hasta, int pagina, CancellationToken ct)
        => ObtenerAsync<RespuestaPaginada<CompraDto>>(string.Create(CultureInfo.InvariantCulture,
            $"/api/compras?pagina={pagina}&estado={Uri.EscapeDataString(estado)}")
            + (proveedor.HasValue ? string.Create(CultureInfo.InvariantCulture, $"&idProveedor={proveedor}") : "")
            + (id.HasValue ? string.Create(CultureInfo.InvariantCulture, $"&id={id}") : "")
            + (desde.HasValue ? string.Create(CultureInfo.InvariantCulture, $"&desde={desde:yyyy-MM-dd}") : "")
            + (hasta.HasValue ? string.Create(CultureInfo.InvariantCulture, $"&hasta={hasta:yyyy-MM-dd}") : ""), ct);

    public Task<CompraDto> DetalleCompraAsync(int id, CancellationToken ct)
        => ObtenerAsync<CompraDto>(string.Create(CultureInfo.InvariantCulture, $"/api/compras/{id}"), ct);

    public Task<CompraDto> RegistrarCompraAsync(CrearCompraRequest datos, CancellationToken ct)
        => GuardarAsync<CompraDto>(HttpMethod.Post, "/api/compras", datos, ct);

    public async Task ResolverAsync(int id, bool aprobar, string? motivo, CancellationToken ct)
        => await ResolverAsync(id, aprobar, motivo, null, ct);

    public async Task ResolverAsync(int id, bool aprobar, string? motivo, AprobarCompraRequest? distribucion, CancellationToken ct)
    {
        string accion = aprobar ? "aprobar" : "rechazar";
        await EnviarAsync<object>(HttpMethod.Post, string.Create(CultureInfo.InvariantCulture, $"/aprobaciones/compras/{id}/{accion}"),
            aprobar ? distribucion : new MotivoRechazoRequest { Motivo = motivo ?? "" }, ct);
    }

    private async Task<IReadOnlyList<T>> CatalogoAsync<T>(string ruta, CancellationToken ct)
    {
        var datos = new List<T>();
        int pagina = 1;
        RespuestaPaginada<T> respuesta;
        do
        {
            respuesta = await ObtenerAsync<RespuestaPaginada<T>>(string.Create(CultureInfo.InvariantCulture,
                $"{ruta}?pagina={pagina++}&tamanoPagina=100"), ct);
            datos.AddRange(respuesta.Elementos);
        }
        while (pagina <= respuesta.TotalPaginas && respuesta.Elementos.Count > 0);

        return datos;
    }

    private Task<T> ObtenerAsync<T>(string ruta, CancellationToken ct) where T : class
        => GuardarAsync<T>(HttpMethod.Get, ruta, null, ct);

    private async Task<T> GuardarAsync<T>(HttpMethod metodo, string ruta, object? datos, CancellationToken ct) where T : class
        => await EnviarAsync<T>(metodo, ruta, datos, ct) ?? throw new ApiClienteException("La respuesta está incompleta.");

    private Task<T?> EnviarAsync<T>(HttpMethod metodo, string ruta, object? datos, CancellationToken ct)
    {
        if (contexto.Sesion.UrlServidor is not { } origen || contexto.Sesion.Token is not { } token)
        {
            throw new OperationCanceledException("La sesión ha terminado.");
        }

        return contexto.Cliente.EnviarAsync<T>(metodo, origen, ruta, token, datos, ct);
    }
}
