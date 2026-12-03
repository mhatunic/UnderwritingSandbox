using Microsoft.Extensions.Diagnostics.HealthChecks;
using UnderwritingSandbox.Infrastructure.Quotes;

namespace UnderwritingSandbox.Api.Quotes;

internal sealed class MongoQuoteReadModelHealthCheck(MongoQuoteReadModel readModel) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await readModel.PingAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
