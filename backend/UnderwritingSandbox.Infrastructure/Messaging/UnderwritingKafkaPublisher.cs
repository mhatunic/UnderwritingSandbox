using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class UnderwritingKafkaPublisher(IOptions<UnderwritingKafkaOptions> options) : IDisposable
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
        var delivery = await _producer.ProduceAsync(_topic, new Message<string, string>
        {
            Key = message.PartitionKey,
            Value = message.Payload
        }, cancellationToken);

        if (delivery.Status != PersistenceStatus.Persisted)
            throw new InvalidOperationException($"Kafka did not confirm persistence for event {message.EventId}.");
    }

    public void Dispose() => _producer.Dispose();
}
