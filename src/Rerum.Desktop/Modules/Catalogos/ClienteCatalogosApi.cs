using System.Globalization;
using System.Net.Http;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Modules.Catalogos;

internal enum CatalogoInventario { Categorias, Medidas, Tallas }

internal sealed record FilaCatalogo(int Id, string Nombre, string Prefijo);

internal sealed class ClienteCatalogosApi(ContextoModulo contexto)
{
    public async Task<RespuestaPaginada<FilaCatalogo>> ConsultarAsync(
        CatalogoInventario catalogo, string buscar, int pagina, CancellationToken ct)
    {
        string ruta = Ruta(catalogo) + "?pagina=" + pagina.ToString(CultureInfo.InvariantCulture)
            + "&buscar=" + Uri.EscapeDataString(buscar);
        return catalogo switch
        {
            CatalogoInventario.Categorias => Convertir(await EnviarAsync<RespuestaPaginada<CategoriaAreaDto>>(HttpMethod.Get, ruta, null, ct),
                item => new(item.Id, item.NombreArea, item.CodigoPrefijo)),
            CatalogoInventario.Medidas => Convertir(await EnviarAsync<RespuestaPaginada<MedidaDto>>(HttpMethod.Get, ruta, null, ct),
                item => new(item.Id, item.Nombre, string.Empty)),
            _ => Convertir(await EnviarAsync<RespuestaPaginada<TallaDto>>(HttpMethod.Get, ruta, null, ct),
                item => new(item.Id, item.Nombre, string.Empty))
        };
    }

    public async Task GuardarAsync(CatalogoInventario catalogo, int? id, string nombre, string prefijo, CancellationToken ct)
    {
        string ruta = Ruta(catalogo);
        object datos = catalogo == CatalogoInventario.Categorias
            ? new GuardarCategoriaAreaRequest { NombreArea = nombre, CodigoPrefijo = prefijo }
            : new GuardarCatalogoSimpleRequest { Nombre = nombre };
        HttpMethod metodo = HttpMethod.Post;
        if (id is int clave)
        {
            metodo = HttpMethod.Put;
            ruta += "/" + clave.ToString(CultureInfo.InvariantCulture);
        }

        _ = await EnviarAsync<System.Text.Json.JsonElement>(metodo, ruta, datos, ct);
    }

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string ruta, object? datos, CancellationToken ct)
    {
        if (contexto.Sesion.UrlServidor is not { } origen || contexto.Sesion.Token is not { } token)
        {
            throw new OperationCanceledException("La sesión ha finalizado.");
        }

        return await contexto.Cliente.EnviarAsync<T>(metodo, origen, ruta, token, datos, ct)
            ?? throw new ApiClienteException(System.Net.HttpStatusCode.BadGateway, "respuesta_invalida", "La respuesta del servidor está incompleta.");
    }

    private static string Ruta(CatalogoInventario catalogo) => "/api/catalogos/" + (catalogo switch
    {
        CatalogoInventario.Categorias => "categorias-area",
        CatalogoInventario.Medidas => "medidas",
        _ => "tallas"
    });

    private static RespuestaPaginada<FilaCatalogo> Convertir<T>(RespuestaPaginada<T> pagina, Func<T, FilaCatalogo> convertir)
        => new()
        {
            Pagina = pagina.Pagina,
            TamanoPagina = pagina.TamanoPagina,
            Total = pagina.Total,
            Elementos = pagina.Elementos.Select(convertir).ToArray()
        };
}
