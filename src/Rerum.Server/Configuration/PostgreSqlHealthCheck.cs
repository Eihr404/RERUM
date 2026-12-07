using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rerum.Infrastructure.Persistence;

namespace Rerum.Server.Configuration;

internal sealed class PostgreSqlHealthCheck(IServiceProvider servicios) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var baseDatos = servicios.GetService<RerumDbContext>();
        if (baseDatos is null)
        {
            return HealthCheckResult.Unhealthy("Conexión sin configurar.");
        }

        return await baseDatos.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("PostgreSQL no está disponible.");
    }
}
