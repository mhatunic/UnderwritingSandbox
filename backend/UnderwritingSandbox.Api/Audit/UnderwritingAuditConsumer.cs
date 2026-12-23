using System.Diagnostics;
using Confluent.Kafka;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Audit;
using UnderwritingSandbox.Api.Events;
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
                using var activity = UnderwritingKafkaTelemetry.StartProcessing(record, kafka.AuditGroupId);
                try
                {
                    var @event = UnderwritingKafkaEventReader.Read(record.Message);
                    activity?.SetTag("messaging.message.id", @event.EventId.ToString());
                    activity?.SetTag("underwriting.event.type", @event.EventType);
                    await using (var scope = scopeFactory.CreateAsyncScope())
                    {
                        var store = scope.ServiceProvider.GetRequiredService<IAuditEntryStore>();
                        await store.TryAppendAsync(@event, stoppingToken);
                    }

                    // A duplicate is safe to commit as the original audit row already exists.
                    consumer.Commit(record);
                    logger.LogInformation("Audit consumer committed {UnderwritingEventType} event {UnderwritingEventId}.",
                        @event.EventType, @event.EventId);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    activity?.SetStatus(ActivityStatusCode.Error);
                    logger.LogWarning("Audit consumer failed to process Kafka record {KafkaOffset}.", record.TopicPartitionOffset);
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
}
