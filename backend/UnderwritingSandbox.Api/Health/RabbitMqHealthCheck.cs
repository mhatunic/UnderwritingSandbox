using Microsoft.Extensions.Diagnostics.HealthChecks;
using UnderwritingSandbox.Infrastructure.Messaging;

namespace UnderwritingSandbox.Api.Health;

internal sealed class RabbitMqHealthCheck(BindRabbitMqConnection connections) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var connection = await connections.GetAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
