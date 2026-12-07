using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rerum.Application.Configuration;
using Rerum.Infrastructure.Autenticacion;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;
using Rerum.Server.Autorizacion;
using Rerum.Server.Configuration;
using Rerum.Server.Endpoints;

await Program.CrearAplicacion(args).RunAsync();

public partial class Program
{
    public static WebApplication CrearAplicacion(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            options.UseUtcTimestamp = true;
        });

        builder.Services.AddProblemDetails();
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
