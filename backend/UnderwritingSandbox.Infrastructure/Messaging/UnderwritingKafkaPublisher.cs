using System.Diagnostics;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class UnderwritingKafkaPublisher(IOptions<UnderwritingKafkaOptions> options,
    ILogger<UnderwritingKafkaPublisher> logger) : IDisposable
{
    private readonly string _topic = options.Value.Topic;
    private readonly IProducer<string, string> _producer = new ProducerBuilder<string, string>(new ProducerConfig
    {
        BootstrapServers = options.Value.BootstrapServers,
        Acks = Acks.All,
        EnableIdempotence = true,
        Partitioner = Partitioner.Murmur2Random,
        AllowAutoCreateTopics = false,
        MessageTimeoutMs = 5_000
    }).Build();

    public async Task PublishAsync(UnderwritingOutboxMessage message, CancellationToken cancellationToken)
    {
        ActivityContext.TryParse(message.TraceParent, message.TraceState, isRemote: false, out var parent);
        using var activity = UnderwritingKafkaTelemetry.Source.StartActivity("underwriting event publish",
            ActivityKind.Producer, parent);
        activity?.SetTag("messaging.system", "kafka");
        activity?.SetTag("messaging.destination.name", _topic);
        activity?.SetTag("messaging.message.id", message.EventId.ToString());

        try
        {
            var delivery = await _producer.ProduceAsync(_topic, new Message<string, string>
            {
                Key = message.PartitionKey,
                Value = message.Payload,
                Headers = UnderwritingKafkaTelemetry.CreateHeaders(activity?.Id ?? message.TraceParent,
                    activity?.TraceStateString ?? message.TraceState)
            }, cancellationToken);

            if (delivery.Status != PersistenceStatus.Persisted)
                throw new InvalidOperationException($"Kafka did not confirm persistence for event {message.EventId}.");

            logger.LogInformation("Published underwriting event {UnderwritingEventId} to Kafka.", message.EventId);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogWarning(exception, "Kafka publish failed for underwriting event {UnderwritingEventId}.",
                message.EventId);
            throw;
        }
    }

    public void Dispose() => _producer.Dispose();
}
