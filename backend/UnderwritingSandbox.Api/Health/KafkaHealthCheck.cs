using Confluent.Kafka;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Infrastructure.Messaging;

namespace UnderwritingSandbox.Api.Health;

internal sealed class KafkaHealthCheck(IOptions<UnderwritingKafkaOptions> options) : IHealthCheck
{
    private static readonly TimeSpan MetadataTimeout = TimeSpan.FromSeconds(3);

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var settings = options.Value;
        using var client = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = settings.BootstrapServers
        }).Build();

        // Listing existing topics does not implicitly create a missing underwriting topic.
        var metadata = client.GetMetadata(MetadataTimeout);
        var topic = metadata.Topics.SingleOrDefault(topic => topic.Topic == settings.Topic);
        var ready = topic is { Error.IsError: false, Partitions.Count: > 0 }
            && topic.Partitions.All(partition => !partition.Error.IsError && partition.Leader >= 0);

        return Task.FromResult(ready
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The underwriting Kafka topic is unavailable."));
    }
}
