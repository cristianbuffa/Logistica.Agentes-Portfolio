using Logistica.Agentes.Infraestructura.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Logistica.Agentes.Api;

public sealed class PostgreSqlHealthCheck(LogisticaDbContext context) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext healthContext,
        CancellationToken cancellationToken = default)
    {
        var databaseAvailable = await context.Database.CanConnectAsync(cancellationToken);
        return databaseAvailable
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("PostgreSQL no está disponible.");
    }
}
