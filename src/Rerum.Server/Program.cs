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
using Rerum.Server.Errores;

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
        // El evento estructurado de la solicitud conserva el estado y la correlación sin SQL ni excepciones del proveedor.
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None);
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.None);
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Query", LogLevel.None);
        builder.Logging.AddFilter("Npgsql", LogLevel.None);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);

        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ManejadorErrorApi>();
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

        app.Use(async (contexto, siguiente) =>
        {
            string correlacion = contexto.TraceIdentifier;
            contexto.Response.OnStarting(() =>
            {
                contexto.Response.Headers[ErrorApi.Encabezado] = correlacion;
                return Task.CompletedTask;
            });
            using var alcance = app.Logger.BeginScope(new Dictionary<string, object?> { ["Correlacion"] = correlacion });
            try
            {
                await siguiente(contexto).ConfigureAwait(false);
            }
            finally
            {
                string metodo = contexto.Request.Method is "GET" or "HEAD" or "POST" or "PUT" or "PATCH" or "DELETE" or "OPTIONS"
                    ? contexto.Request.Method : "OTRO";
                RegistrarSolicitud(app.Logger, metodo, contexto.Response.StatusCode);
            }
        });
        app.UseExceptionHandler();
        app.UseStatusCodePages(contexto => ErrorApi.Estado(contexto.HttpContext.Response.StatusCode)
            .ExecuteAsync(contexto.HttpContext));

        app.Use(async (contexto, siguiente) =>
        {
            if (!contexto.Request.IsHttps && !EsSaludHttpDeDesarrollo(contexto.Request))
            {
                await ErrorApi.EscribirAsync(contexto, 400, "https_requerido", "La API requiere HTTPS.")
                    .ConfigureAwait(false);
                return;
            }

            await siguiente(contexto).ConfigureAwait(false);
        });

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UsarSoloLectura();
        MiddlewarePasswordObligatoria.UsarPasswordObligatoria(app);
        app.UseAuthorization();
        var ventanaRespaldo = new VentanaRespaldo();
        app.Use(ventanaRespaldo.EjecutarAsync);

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
        app.MapAuditoriaEndpoints();
        app.MapUsuariosEndpoints();
        app.MapTrabajadoresEndpoints();
        app.MapCatalogosInventarioEndpoints();
        app.MapProductosEndpoints();
        app.MapAdquisicionesEndpoints();
        app.MapMovimientosEndpoints();
        app.MapDocumentosOperacionesEndpoints();
        app.MapPrestamosEndpoints();
        app.MapBajasEndpoints();
        app.MapImportacionEndpoints();
        app.MapRespaldosEndpoints();
        app.MapIndicadoresEndpoints();

        return app;
    }

    [LoggerMessage(EventId = 1500, Level = LogLevel.Information, Message = "Solicitud {Metodo} terminada con estado {Estado}")]
    private static partial void RegistrarSolicitud(ILogger logger, string metodo, int estado);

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
