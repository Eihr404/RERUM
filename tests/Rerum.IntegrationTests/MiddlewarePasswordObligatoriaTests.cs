using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Server.Autenticacion;

namespace Rerum.IntegrationTests;

public sealed class MiddlewarePasswordObligatoriaTests
{
    [Theory]
    [InlineData("/api/protegido")]
    [InlineData("/health/ready/otra-ruta")]
    [InlineData("/auth/usuarios/1/revocar")]
    public async Task CuentaConCambioPendienteBloqueaRutasGenerales(string ruta)
    {
        (HttpStatusCode estado, JsonDocument? cuerpo) = await EjecutarPeticionAsync(
            HttpMethod.Get,
            ruta,
            debeCambiarPassword: true);

        using (cuerpo)
        {
            Assert.Equal(HttpStatusCode.Forbidden, estado);
            Assert.NotNull(cuerpo);
            Assert.Equal(
                "cambio_password_requerido",
                cuerpo.RootElement.GetProperty("codigo").GetString());
        }
    }

    [Theory]
    [InlineData("GET", "/auth/me")]
    [InlineData("POST", "/auth/logout")]
    [InlineData("POST", "/auth/change-password")]
    [InlineData("GET", "/health")]
    [InlineData("GET", "/health/ready")]
    public async Task CuentaConCambioPendientePermiteRutasAutorizadas(string metodo, string ruta)
    {
        (HttpStatusCode estado, JsonDocument? cuerpo) = await EjecutarPeticionAsync(
            new HttpMethod(metodo),
            ruta,
            debeCambiarPassword: true);

        using (cuerpo)
        {
            Assert.Equal(HttpStatusCode.OK, estado);
        }
    }

    [Fact]
    public async Task CuentaSinCambioPendienteAccedeARutasGenerales()
    {
        (HttpStatusCode estado, JsonDocument? cuerpo) = await EjecutarPeticionAsync(
            HttpMethod.Get,
            "/api/protegido",
            debeCambiarPassword: false);

        using (cuerpo)
        {
            Assert.Equal(HttpStatusCode.OK, estado);
        }
    }

    private static async Task<(HttpStatusCode Estado, JsonDocument? Cuerpo)> EjecutarPeticionAsync(
        HttpMethod metodo,
        string ruta,
        bool debeCambiarPassword)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(
            ["--urls=http://127.0.0.1:0"]);
        builder.Services.AddSingleton<IContextoUsuario>(_ =>
        {
            ContextoUsuario contexto = new();
            contexto.Establecer(new Usuario
            {
                Id = 1,
                Username = "admin.inicial",
                Rol = RolUsuario.Admin,
                Activo = true,
                DebeCambiarPassword = debeCambiarPassword
            });
            return contexto;
        });

        await using WebApplication app = builder.Build();
        MiddlewarePasswordObligatoria.UsarPasswordObligatoria(app);

        app.MapMethods(
            "/{**resto}",
            ["GET", "POST"],
            static () => Results.Ok(new { permitido = true }));

        await app.StartAsync();
        try
        {
            using var cliente = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using HttpResponseMessage respuesta = await cliente.SendAsync(new HttpRequestMessage(metodo, ruta));
            string contenido = await respuesta.Content.ReadAsStringAsync();
            JsonDocument? cuerpo = string.IsNullOrWhiteSpace(contenido)
                ? null
                : JsonDocument.Parse(contenido);
            return (respuesta.StatusCode, cuerpo);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
