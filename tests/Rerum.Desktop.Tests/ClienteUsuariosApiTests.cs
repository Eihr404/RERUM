using System.Net;
using System.Net.Http;
using System.Text;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Usuarios.Services;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Tests;

public sealed class ClienteUsuariosApiTests
{
    [Fact]
    public async Task SoloUnaSesionRealmenteNoAutenticadaFinalizaLaSesionLocal()
    {
        int solicitudes = 0;
        using ClienteApi http = new(new Handler(_ =>
        {
            HttpStatusCode estado = solicitudes++ == 0 ? HttpStatusCode.Conflict : HttpStatusCode.Unauthorized;
            string codigo = estado == HttpStatusCode.Conflict ? "confirmacion_fallida" : "no_autenticado";
            return Task.FromResult(new HttpResponseMessage(estado)
            {
                Content = new StringContent(
                    $"{{\"codigo\":\"{codigo}\",\"mensaje\":\"Respuesta de prueba.\"}}",
                    Encoding.UTF8,
                    "application/json")
            });
        }), TimeSpan.FromSeconds(5));

        var sesion = new AlmacenSesionEnMemoria();
        sesion.Establecer("token-sintetico", new UsuarioDto
        {
            Id = 1,
            Rol = "r_admin",
            Activo = true,
            EsPresidente = true
        }, new Uri("https://rerum.local"));
        var gestor = new GestorSesionFalso(sesion);
        var cliente = new ClienteUsuariosApi(new ClienteModuloApi(http, sesion: sesion, gestor: gestor));
        var solicitud = new CambiarRolUsuarioRequest { Rol = "r_asistente", PasswordActual = "incorrecta" };

        ApiClienteException confirmacion = await Assert.ThrowsAsync<ApiClienteException>(() =>
            cliente.CambiarRolAsync(new Uri("https://rerum.local"), "token-sintetico", 2, solicitud));
        Assert.Equal(HttpStatusCode.Conflict, confirmacion.EstadoHttp);
        Assert.Equal("confirmacion_fallida", confirmacion.Codigo);
        Assert.True(sesion.EstaAutenticado);
        Assert.Equal(0, gestor.IntentosFinalizar);

        ApiClienteException sesionInvalida = await Assert.ThrowsAsync<ApiClienteException>(() =>
            cliente.CambiarRolAsync(new Uri("https://rerum.local"), "token-sintetico", 2, solicitud));
        Assert.Equal(HttpStatusCode.Unauthorized, sesionInvalida.EstadoHttp);
        Assert.Equal("no_autenticado", sesionInvalida.Codigo);
        Assert.False(sesion.EstaAutenticado);
        Assert.Equal(1, gestor.IntentosFinalizar);
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request);
    }

    private sealed class GestorSesionFalso(IAlmacenSesion sesion) : IGestorSesionCliente
    {
        public event EventHandler<SesionFinalizadaEventArgs>? SesionFinalizada;

        public int IntentosFinalizar { get; private set; }

        public Task<EstadoVerificacionSesion> VerificarSesionAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(EstadoVerificacionSesion.Valida);

        public Task CerrarSesionAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void ManejarNoAutenticado(string? mensaje = null)
        {
            IntentosFinalizar++;
            sesion.Limpiar();
            SesionFinalizada?.Invoke(this, new SesionFinalizadaEventArgs(MotivoCierreSesion.ExpiradaORevocada, mensaje));
        }
    }
}
