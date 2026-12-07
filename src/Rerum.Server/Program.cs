using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rerum.Application.Configuration;
using Rerum.Contracts.Comun;
using Rerum.Infrastructure.Autenticacion;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;
using Rerum.Server.Autorizacion;
using Rerum.Server.Configuration;
using Rerum.Server.Endpoints;

await Program.CrearAplicacion(args).RunAsync();

public partial class Program
{
    public static WebApplication CrearAplicacion(string[] args, Action<WebApplicationBuilder>? configurarHost = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        configurarHost?.Invoke(builder);

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            options.UseUtcTimestamp = true;
        });

        builder.Services.AddProblemDetails();
        builder.Services.AddRateLimiter(opciones =>
        {
            opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opciones.AddPolicy("login", contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
                static _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });
        string? cadenaConexion = builder.Configuration.GetConnectionString("Rerum");
        if (!string.IsNullOrWhiteSpace(cadenaConexion))
        {
            builder.Services.AgregarPersistencia(cadenaConexion);
        }

        builder.Services.AddHealthChecks()
            .AddCheck<PostgreSqlHealthCheck>("postgresql", timeout: TimeSpan.FromSeconds(5));

        builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
        AuthOptions authOpciones = builder.Configuration
            .GetSection(AuthOptions.SectionName)
            .Get<AuthOptions>() ?? new AuthOptions();
        builder.Services.AgregarAutenticacion(authOpciones);
        builder.Services.AgregarAutenticacionWeb();
        builder.Services.AgregarAutorizacionRerum();
        builder.Services.Configure<BajaFisicaOptions>(builder.Configuration.GetSection(BajaFisicaOptions.SectionName));
        builder.Services.Configure<PrestamosOptions>(builder.Configuration.GetSection(PrestamosOptions.SectionName));
        builder.Services.Configure<ArchivosOptions>(builder.Configuration.GetSection(ArchivosOptions.SectionName));
        builder.Services.Configure<RespaldosOptions>(builder.Configuration.GetSection(RespaldosOptions.SectionName));
        builder.Services.Configure<ImportacionOptions>(builder.Configuration.GetSection(ImportacionOptions.SectionName));

        var rutas = RutasAlmacenamiento.DesdeConfiguracion(builder.Configuration, builder.Environment.ContentRootPath);
        builder.Services.AddSingleton(rutas);

        builder.Services.AddOpenApi();

        var app = builder.Build();

        InicializadorAlmacenamiento.Preparar(rutas, app.Logger);

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseExceptionHandler();

        app.Use(async (contexto, siguiente) =>
        {
            if (!contexto.Request.IsHttps && !EsSaludHttpDeDesarrollo(contexto.Request))
            {
                contexto.Response.StatusCode = StatusCodes.Status400BadRequest;
                await contexto.Response.WriteAsJsonAsync(new RespuestaError
                {
                    Codigo = "https_requerido",
                    Mensaje = "La API requiere HTTPS."
                }).ConfigureAwait(false);
                return;
            }

            await siguiente(contexto).ConfigureAwait(false);
        });

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UsarSoloLectura();
        MiddlewarePasswordObligatoria.UsarPasswordObligatoria(app);
        app.UseAuthorization();

        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            Predicate = static _ => false,
            ResponseWriter = EscribirHealthCheckAsync
        });

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            ResponseWriter = EscribirHealthCheckAsync
        });

        app.MapAutenticacionEndpoints();
        app.MapAprobacionesEndpoints();
        app.MapUsuariosEndpoints();
        app.MapTrabajadoresEndpoints();
        app.MapPrestamosEndpoints();
        app.MapBajasEndpoints();
        app.MapImportacionEndpoints();
        app.MapRespaldosEndpoints();

        return app;
    }

    private static bool EsSaludHttpDeDesarrollo(HttpRequest solicitud)
    {
#if DEBUG
        return HttpMethods.IsGet(solicitud.Method)
            && !solicitud.Headers.ContainsKey("Authorization")
            && (solicitud.Path.Equals(new PathString("/health"), StringComparison.OrdinalIgnoreCase)
                || solicitud.Path.Equals(new PathString("/health/ready"), StringComparison.OrdinalIgnoreCase));
#else
        return false;
#endif
    }

    private static Task EscribirHealthCheckAsync(HttpContext contexto, HealthReport reporte)
    {
        contexto.Response.ContentType = "application/json; charset=utf-8";
        return contexto.Response.WriteAsJsonAsync(new
        {
            status = reporte.Status == HealthStatus.Healthy ? "ok" : "error",
            checks = reporte.Entries.ToDictionary(
                entrada => entrada.Key,
                entrada => entrada.Value.Status.ToString()),
            duracionMs = Math.Round(reporte.TotalDuration.TotalMilliseconds, 1)
        });
    }
}
