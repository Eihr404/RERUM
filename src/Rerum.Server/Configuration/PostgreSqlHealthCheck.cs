using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rerum.Infrastructure.Persistence;

namespace Rerum.Server.Configuration;

internal sealed class PostgreSqlHealthCheck(IServiceScopeFactory fabricaAmbitos) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope ambito = fabricaAmbitos.CreateAsyncScope();
        var baseDatos = ambito.ServiceProvider.GetService<RerumDbContext>();
        if (baseDatos is null)
        {
            return HealthCheckResult.Unhealthy("Conexión sin configurar.");
        }

        return await baseDatos.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("PostgreSQL no está disponible.");
    }
}
