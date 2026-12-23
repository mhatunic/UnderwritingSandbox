using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Api.Health;

internal sealed class PostgreSqlHealthCheck(UnderwritingDbContext database) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        await database.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The underwriting database is unavailable.");
}
