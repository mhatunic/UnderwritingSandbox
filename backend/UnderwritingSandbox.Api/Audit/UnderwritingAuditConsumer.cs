using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Audit;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Infrastructure.Messaging;

namespace UnderwritingSandbox.Api.Audit;

internal sealed class UnderwritingAuditConsumer(IServiceScopeFactory scopeFactory,
    IOptions<UnderwritingKafkaOptions> options, ILogger<UnderwritingAuditConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Kafka audit consumer will reconnect from its committed offsets.");
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var kafka = options.Value;
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
            GroupId = kafka.AuditGroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            AllowAutoCreateTopics = false,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false
        }).Build();

        try
        {
            consumer.Subscribe(kafka.Topic);
            while (!stoppingToken.IsCancellationRequested)
            {
                var record = consumer.Consume(stoppingToken);
                try
                {
                    var @event = ReadEvent(record.Message);
                    await using (var scope = scopeFactory.CreateAsyncScope())
                    {
                        var store = scope.ServiceProvider.GetRequiredService<IAuditEntryStore>();
                        await store.TryAppendAsync(@event, stoppingToken);
                    }

                    // A duplicate is safe to commit as the original audit row already exists.
                    consumer.Commit(record);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // The local read position already advanced. Rejoin from committed offsets instead of reading past this record.
                    throw new InvalidOperationException($"Audit processing failed at {record.TopicPartitionOffset}.", exception);
                }
            }
        }
        finally
        {
            try
            {
                consumer.Close();
            }
            catch (KafkaException exception)
            {
                logger.LogDebug(exception, "Could not close the Kafka audit consumer cleanly.");
            }
        }
    }

    private static UnderwritingEvent<JsonElement> ReadEvent(Message<string, string> message)
    {
        if (message.Value is null)
            throw new JsonException("The underwriting event is missing its JSON value.");

        using var document = JsonDocument.Parse(message.Value);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1)
            throw new JsonException("Unsupported underwriting event version. The audit consumer expects version 1.");

        var @event = root.Deserialize<UnderwritingEvent<JsonElement>>(JsonSerializerOptions.Web);
        if (@event is null || @event.EventId == Guid.Empty || @event.SubmissionId <= 0
            || @event.OccurredAt == default || string.IsNullOrWhiteSpace(@event.EventType)
            || string.IsNullOrWhiteSpace(@event.ActorId) || @event.Payload.ValueKind != JsonValueKind.Object
            || message.Key != @event.PartitionKey)
            throw new JsonException("The underwriting event has an invalid envelope or partition key.");

        return @event;
    }
}
