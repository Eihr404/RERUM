using System.Net;
using System.Net.Http;
using System.Text;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Catalogos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.UnitTests.Desktop;

public sealed class CatalogosInventarioViewModelTests
{
    [Fact]
    public async Task ActualizaLosDatosAlVolverAConsultarYMuestraErrorControlado()
    {
        using var transporte = new TransporteCatalogos();
        using var http = new ClienteApi(transporte, TimeSpan.FromSeconds(2));
        var sesion = new AlmacenSesionEnMemoria();
        sesion.Establecer("token-sintetico", new UsuarioDto { Rol = "r_admin" }, new Uri("https://servidor.local/"));
        var modelo = new CatalogosInventarioViewModel(new ClienteCatalogosApi(new(new(http), sesion)));

        await modelo.CargarAsync(CatalogoInventario.Tallas, "", 1, CancellationToken.None);
        Assert.Equal("M", Assert.Single(modelo.Resultado.Elementos).Nombre);
        await modelo.CargarAsync(CatalogoInventario.Tallas, "", 1, CancellationToken.None);
        Assert.Equal("L", Assert.Single(modelo.Resultado.Elementos).Nombre);
        await modelo.CargarAsync(CatalogoInventario.Tallas, "", 1, CancellationToken.None);
        Assert.Empty(modelo.Resultado.Elementos);
        Assert.Equal("Error de prueba", modelo.Mensaje);
    }

    private sealed class TransporteCatalogos : HttpMessageHandler
    {
        private int _consultas;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _consultas++;
            Assert.Equal("/api/catalogos/tallas", request.RequestUri?.AbsolutePath);
            bool correcto = _consultas <= 2;
            string cuerpo = _consultas switch
            {
                1 => """{"elementos":[{"id":1,"nombre":"M"}],"total":1}""",
                2 => """{"elementos":[{"id":1,"nombre":"L"}],"total":1}""",
                _ => """{"codigo":"conflicto","mensaje":"Error de prueba"}"""
            };
            return Task.FromResult(new HttpResponseMessage(correcto ? HttpStatusCode.OK : HttpStatusCode.Conflict)
            {
                Content = new StringContent(cuerpo, Encoding.UTF8, "application/json")
            });
        }
    }
}
