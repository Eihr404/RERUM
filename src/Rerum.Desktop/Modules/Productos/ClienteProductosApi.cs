using System.Globalization;
using System.Net.Http;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Productos;

internal sealed class ClienteProductosApi(ContextoModulo contexto)
{
    public Task<RespuestaPaginada<ProductoDto>> BuscarAsync(string texto, int? categoria, string? tipo, string? estado, string? estadoOperativo,
        int pagina, CancellationToken ct)
        => EnviarAsync<RespuestaPaginada<ProductoDto>>(HttpMethod.Get,
            string.Create(CultureInfo.InvariantCulture, $"/api/productos?buscar={Uri.EscapeDataString(texto)}&pagina={pagina}")
            + (categoria is int id ? string.Create(CultureInfo.InvariantCulture, $"&idCategoria={id}") : "")
            + (tipo is null ? "" : "&tipo=" + Uri.EscapeDataString(tipo))
            + (estado is null ? "" : "&estado=" + Uri.EscapeDataString(estado))
            + (estadoOperativo is null ? "" : "&estadoOperativo=" + Uri.EscapeDataString(estadoOperativo)), null, ct);

    public Task<DetalleProductoDto> DetalleAsync(string codigo, CancellationToken ct)
        => EnviarAsync<DetalleProductoDto>(HttpMethod.Get, Ruta("detalle", codigo), null, ct);

    public Task<DetalleProductoDto> SeleccionarPorCodigoAsync(string codigo, CancellationToken ct)
        => EnviarAsync<DetalleProductoDto>(HttpMethod.Get, Ruta("detalle", codigo) + "&seleccion=true", null, ct);

    public Task<DetalleProductoDto> GuardarAsync(string codigo, EditarDatosProductoRequest datos, CancellationToken ct)
        => EnviarAsync<DetalleProductoDto>(HttpMethod.Put, Ruta("detalle", codigo), datos, ct);

    public Task<ImagenProductoDto> ImagenAsync(string codigo, CancellationToken ct)
        => EnviarAsync<ImagenProductoDto>(HttpMethod.Get, Ruta("imagen", codigo), null, ct);

    public async Task<IReadOnlyList<CategoriaAreaDto>> CategoriasAsync(CancellationToken ct)
    {
        List<CategoriaAreaDto> categorias = [];
        int pagina = 1;
        RespuestaPaginada<CategoriaAreaDto> datos;
        do
        {
            datos = await EnviarAsync<RespuestaPaginada<CategoriaAreaDto>>(HttpMethod.Get,
                "/api/productos/categorias?pagina=" + pagina.ToString(CultureInfo.InvariantCulture), null, ct);
            categorias.AddRange(datos.Elementos);
            pagina++;
        }
        while (pagina <= datos.TotalPaginas && datos.Elementos.Count > 0);

        return categorias;
    }

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string ruta, object? datos, CancellationToken ct) where T : class
    {
        if (contexto.Sesion.UrlServidor is not { } origen || contexto.Sesion.Token is not { } token)
        {
            throw new OperationCanceledException("La sesión ha finalizado.");
        }

        return await contexto.Cliente.EnviarAsync<T>(metodo, origen, ruta, token, datos, ct)
            ?? throw new Services.ApiClienteException("La respuesta del servidor está incompleta.");
    }

    private static string Ruta(string accion, string codigo) => "/api/productos/" + accion + "?codigo=" + Uri.EscapeDataString(codigo);
}
