using Rerum.Contracts.Comun;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Catalogos;

internal sealed class CatalogosInventarioViewModel(ClienteCatalogosApi cliente)
{
    public RespuestaPaginada<FilaCatalogo> Resultado { get; private set; } = new();
    public string Mensaje { get; private set; } = string.Empty;

    public async Task CargarAsync(CatalogoInventario catalogo, string filtro, int pagina, CancellationToken ct)
    {
        Resultado = new();
        try
        {
            var resultado = await cliente.ConsultarAsync(catalogo, filtro, pagina, ct);
            ct.ThrowIfCancellationRequested();
            Resultado = resultado;
            Mensaje = resultado.Total == 0 ? "No hay registros para esta búsqueda." : string.Empty;
        }
        catch (ApiClienteException ex) when (!ct.IsCancellationRequested)
        {
            Mensaje = ex.Message;
        }
    }
}
