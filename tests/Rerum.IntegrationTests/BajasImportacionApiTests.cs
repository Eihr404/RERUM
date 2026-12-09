using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rerum.Application.Abstractions;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Bajas;
using Rerum.Application.Importaciones;
using Rerum.Application.Respaldos;
using Rerum.Contracts.Bajas;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Importaciones;
using Rerum.Contracts.Respaldos;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Server.Autenticacion;
using Rerum.Server.Autorizacion;
using Rerum.Server.Endpoints;

namespace Rerum.IntegrationTests;

public sealed class BajasImportacionApiTests
{
    [Fact]
    public async Task BajasApiExigeAdministradorYDevuelveAltaYListado()
    {
        await using EntornoApi entorno = await EntornoApi.CrearAsync();

        using HttpResponseMessage prohibido = await entorno.EnviarAsync("r_asistente", HttpMethod.Post, "/bajas",
            JsonContent.Create(new { CodigoBarras = "SL1-ADM-0001", Tipo = "LOGICA", Motivo = "Daño", Justificacion = "No reparable" }));
        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);

        using HttpResponseMessage creado = await entorno.EnviarAsync("r_admin", HttpMethod.Post, "/bajas",
            JsonContent.Create(new { CodigoBarras = "SL1-ADM-0001", Tipo = "LOGICA", Motivo = "Daño", Justificacion = "No reparable" }));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        Assert.Equal("/bajas/1", creado.Headers.Location?.AbsolutePath);

        using HttpResponseMessage listado = await entorno.EnviarAsync("r_admin", HttpMethod.Get, "/bajas");
        Assert.Equal(HttpStatusCode.OK, listado.StatusCode);
        Assert.Equal("SL1-ADM-0001", (await listado.Content.ReadFromJsonAsync<BajaDto[]>())?.Single().CodigoBarrasSnapshot);
        Assert.Equal("Daño", entorno.Bajas.UltimaSolicitud?.Motivo);
    }

    [Fact]
    public async Task ImportacionApiValidaExtensionYEnvioMultipartYExigeAdministrador()
    {
        await using EntornoApi entorno = await EntornoApi.CrearAsync();

        using HttpResponseMessage prohibido = await entorno.EnviarArchivoAsync("r_asistente", "/importacion/preview", "inventario.xlsx", [1, 2, 3]);
        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);

        using HttpResponseMessage formato = await entorno.EnviarArchivoAsync("r_admin", "/importacion/preview", "inventario.csv", [1, 2, 3]);
        Assert.Equal(HttpStatusCode.BadRequest, formato.StatusCode);

        using HttpResponseMessage preview = await entorno.EnviarArchivoAsync("r_admin", "/importacion/preview", "inventario.xlsx", [1, 2, 3]);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        ResultadoImportacionDto? cuerpo = await preview.Content.ReadFromJsonAsync<ResultadoImportacionDto>();
        Assert.Equal("inventario.xlsx", cuerpo?.Importacion.NombreArchivo);
        Assert.Equal("inventario.xlsx", entorno.Importacion.UltimoNombreArchivo);

        using HttpResponseMessage confirmar = await entorno.EnviarArchivoAsync("r_admin", "/importacion/confirmar", "inventario.xlsx", [4, 5, 6]);
        Assert.Equal(HttpStatusCode.OK, confirmar.StatusCode);
        Assert.Equal(1, entorno.Importacion.Confirmaciones);
    }

    [Fact]
    public void LectorExcelLeeColumnasAHaPartirDeLaFilaInicialEnLaHojaConfigurada()
    {
        using var contenido = new MemoryStream();
        using (var libro = new XLWorkbook())
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Inventario Fisico (2)");
            hoja.Cell(3, 3).Value = "Encabezado";
            hoja.Cell(4, 1).Value = 17;
            hoja.Cell(4, 2).Value = 8;
            hoja.Cell(4, 3).Value = "Silla beige";
            hoja.Cell(4, 4).Value = "Sala 1";
            hoja.Cell(4, 5).Value = "SL1-ADM";
            hoja.Cell(4, 6).Value = "SL1-ADM-0001";
            libro.SaveAs(contenido);
        }

        contenido.Position = 0;
        FilaInventarioExcel fila = Assert.Single(new Rerum.Infrastructure.Importaciones.LectorInventarioExcel()
            .Leer(contenido, "Inventario Fisico (2)", 4));

        Assert.Equal(4, fila.Fila);
        Assert.Equal("17", fila.Id);
        Assert.Equal("8", fila.Cantidad);
        Assert.Equal("Silla beige", fila.Descripcion);
        Assert.Equal("Sala 1", fila.Area);
        Assert.Equal("SL1-ADM", fila.Prefijo);
        Assert.Equal("SL1-ADM-0001", fila.Codigo);
    }

    [ExcelInstitucionalFact]
    public void LectorExcelLeeElLibroRealCuandoSeConfiguraSuRuta()
    {
        string ruta = Environment.GetEnvironmentVariable("RERUM_INVENTARIO_XLSX")!;
        Assert.True(File.Exists(ruta), "La ruta autorizada del Excel institucional debe existir.");

        using FileStream archivo = File.OpenRead(ruta);
        IReadOnlyList<FilaInventarioExcel> filas = new Rerum.Infrastructure.Importaciones.LectorInventarioExcel()
            .Leer(archivo, "Inventario Fisico (2)", 4);

        Assert.Equal(369, filas.Count);
        Assert.Equal(4, filas[0].Fila);
        Assert.Equal(372, filas[^1].Fila);
        Assert.All(filas, fila =>
        {
            Assert.False(string.IsNullOrWhiteSpace(fila.Descripcion));
            Assert.False(string.IsNullOrWhiteSpace(fila.Area));
            Assert.False(string.IsNullOrWhiteSpace(fila.Prefijo));
            Assert.False(string.IsNullOrWhiteSpace(fila.Codigo));
        });
    }

    [Fact]
    public async Task RestauracionDeRespaldoPorApiDevuelveConflictoSiLaRestauracionFalla()
    {
        await using EntornoApi entorno = await EntornoApi.CrearAsync();

        using HttpResponseMessage respuesta = await entorno.EnviarAsync(
            "r_admin", HttpMethod.Post, "/respaldos/1/restaurar-prueba");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        ResultadoRestauracionPrueba? resultado = await respuesta.Content.ReadFromJsonAsync<ResultadoRestauracionPrueba>();
        Assert.False(resultado?.Exitoso);
        Assert.Equal("No configurado", resultado?.Mensaje);
    }

    private sealed class EntornoApi : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly HttpClient _cliente;

        private EntornoApi(WebApplication app, HttpClient cliente, ServicioBajasFalso bajas, ServicioImportacionFalso importacion)
            => (_app, _cliente, Bajas, Importacion) = (app, cliente, bajas, importacion);

        public ServicioBajasFalso Bajas { get; }

        public ServicioImportacionFalso Importacion { get; }

        public static async Task<EntornoApi> CrearAsync()
        {
            var bajas = new ServicioBajasFalso();
            var importacion = new ServicioImportacionFalso();
            WebApplicationBuilder builder = WebApplication.CreateBuilder(["--urls=http://127.0.0.1:0"]);
            builder.Services.AddScoped<IContextoUsuario, ContextoUsuario>();
            builder.Services.AddSingleton<IAprobacionesService, AprobacionesFalsas>();
            builder.Services.AddSingleton<IBajasService>(bajas);
            builder.Services.AddSingleton<IImportacionService>(importacion);
            builder.Services.AddSingleton<IRespaldosService, RespaldosFalsos>();
            builder.Services.AddAuthentication("Pruebas")
                .AddScheme<AuthenticationSchemeOptions, AutenticacionFalsa>("Pruebas", _ => { });
            builder.Services.AddAuthorization(PoliticasRerum.Configurar);

            WebApplication app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapBajasEndpoints();
            app.MapImportacionEndpoints();
            app.MapRespaldosEndpoints();
            await app.StartAsync();
            return new EntornoApi(app, new HttpClient { BaseAddress = new Uri(app.Urls.Single()) }, bajas, importacion);
        }

        public async Task<HttpResponseMessage> EnviarAsync(string rol, HttpMethod metodo, string ruta, HttpContent? cuerpo = null)
        {
            using var solicitud = new HttpRequestMessage(metodo, ruta) { Content = cuerpo };
            solicitud.Headers.Add("X-Rol-Prueba", rol);
            return await _cliente.SendAsync(solicitud);
        }

        public async Task<HttpResponseMessage> EnviarArchivoAsync(string rol, string ruta, string nombre, byte[] bytes)
        {
            var contenido = new MultipartFormDataContent();
            var archivo = new ByteArrayContent(bytes);
            archivo.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            contenido.Add(archivo, "archivo", nombre);
            using (contenido)
            {
                return await EnviarAsync(rol, HttpMethod.Post, ruta, contenido);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _cliente.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private sealed class AutenticacionFalsa(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IContextoUsuario contexto) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string? rol = Request.Headers["X-Rol-Prueba"].FirstOrDefault();
            if (rol is null)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            RolUsuario rolDominio = rol == "r_admin" ? RolUsuario.Admin : RolUsuario.Asistente;
            Usuario usuario = new() { Id = 1, Username = "prueba", Nombres = "Usuario de prueba", Rol = rolDominio };
            contexto.Establecer(usuario);
            ClaimsIdentity identidad = new([new Claim(ClaimTypes.Role, rol)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identidad), Scheme.Name)));
        }
    }

    private sealed class ServicioBajasFalso : IBajasService
    {
        public SolicitudBaja? UltimaSolicitud { get; private set; }

        public Task<IReadOnlyList<BajaResultado>> ListarAsync(FiltroBajas filtro, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BajaResultado>>([Resultado()]);

        public Task<BajaResultado> ObtenerAsync(int idBaja, CancellationToken cancellationToken = default)
            => Task.FromResult(Resultado());

        public Task<BajaResultado> CrearAsync(SolicitudBaja solicitud, CancellationToken cancellationToken = default)
        {
            UltimaSolicitud = solicitud;
            return Task.FromResult(Resultado());
        }

        private static BajaResultado Resultado() => new(
            1, 1, "Administradora", "SL1-ADM-0001", "SL1-ADM-0001", "Silla beige", null,
            "Daño", "No reparable", DateTimeOffset.UtcNow, "LOGICA", null, null, "APROBADA",
            DateTimeOffset.UtcNow, null, null);
    }

    private sealed class ServicioImportacionFalso : IImportacionService
    {
        public string? UltimoNombreArchivo { get; private set; }

        public int Confirmaciones { get; private set; }

        public async Task<ResultadoImportacion> PrevisualizarAsync(Stream archivo, string nombreArchivo, CancellationToken cancellationToken = default)
        {
            UltimoNombreArchivo = nombreArchivo;
            await archivo.CopyToAsync(Stream.Null, cancellationToken);
            return Resultado(nombreArchivo);
        }

        public async Task<ResultadoImportacion> ConfirmarAsync(Stream archivo, string nombreArchivo, CancellationToken cancellationToken = default)
        {
            UltimoNombreArchivo = nombreArchivo;
            Confirmaciones++;
            await archivo.CopyToAsync(Stream.Null, cancellationToken);
            return Resultado(nombreArchivo);
        }

        public Task<IReadOnlyList<ResultadoImportacion>> HistorialAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ResultadoImportacion>>([Resultado("inventario.xlsx")]);

        private static ResultadoImportacion Resultado(string nombre) => new(
            1, nombre, DateTimeOffset.UtcNow, 1, "Administradora", 1, 1, 0, "COMPLETADA", [], []);
    }

    private sealed class AprobacionesFalsas : IAprobacionesService
    {
        public Task<BandejaAprobacionesResultado> ListarPendientesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new BandejaAprobacionesResultado());

        public Task ResolverAsync(
            TipoSolicitudAprobacion tipo,
            int idSolicitud,
            bool aprobar,
            string? motivoRechazo = null,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class RespaldosFalsos : IRespaldosService
    {
        public Task<IReadOnlyList<RespaldoResultado>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<RespaldoResultado>>([]);

        public Task<RespaldoResultado> GenerarAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<VerificacionRespaldoResultado> VerificarAsync(int idRespaldo, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(int idRespaldo, CancellationToken cancellationToken = default)
            => Task.FromResult(new ResultadoRestauracionPrueba(false, string.Empty, 0, "No configurado"));

        public Task<RestauracionVigenteResultado> RestaurarSobreVigenteAsync(
            int idRespaldo,
            string? confirmacion,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}

internal sealed class ExcelInstitucionalFactAttribute : FactAttribute
{
    public ExcelInstitucionalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RERUM_INVENTARIO_XLSX")))
        {
            Skip = "Aceptación externa: requiere RERUM_INVENTARIO_XLSX con un archivo autorizado.";
        }
    }
}
