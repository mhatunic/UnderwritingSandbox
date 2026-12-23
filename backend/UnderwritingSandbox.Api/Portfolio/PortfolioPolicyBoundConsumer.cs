using System.Diagnostics;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Api.Events;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Portfolio;

namespace UnderwritingSandbox.Api.Portfolio;

internal sealed class PortfolioPolicyBoundConsumer(MongoPortfolioReadModel portfolio,
    IOptions<UnderwritingKafkaOptions> options, ILogger<PortfolioPolicyBoundConsumer> logger) : BackgroundService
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
                logger.LogWarning(exception, "Kafka portfolio consumer will reconnect from its committed offsets.");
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
            GroupId = kafka.PortfolioGroupId,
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
                using var activity = UnderwritingKafkaTelemetry.StartProcessing(record, kafka.PortfolioGroupId);
                try
                {
                    var @event = UnderwritingKafkaEventReader.Read(record.Message);
                    activity?.SetTag("messaging.message.id", @event.EventId.ToString());
                    activity?.SetTag("underwriting.event.type", @event.EventType);
                    var projectsPolicy = @event.EventType == UnderwritingEventTypes.PolicyBound;
                    if (projectsPolicy)
                    {
                        var policy = ReadPolicy(@event);
                        await portfolio.UpsertAsync(policy, stoppingToken);
                    }

                    consumer.Commit(record);
                    logger.LogInformation(
                        "Portfolio consumer committed {UnderwritingEventType} event {UnderwritingEventId}; policy projected: {PolicyProjected}.",
                        @event.EventType, @event.EventId, projectsPolicy);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    activity?.SetStatus(ActivityStatusCode.Error);
                    logger.LogWarning("Portfolio consumer failed to process Kafka record {KafkaOffset}.", record.TopicPartitionOffset);
                    // Rejoin from the committed offset instead of consuming past the failed record.
                    throw new InvalidOperationException($"Portfolio processing failed at {record.TopicPartitionOffset}.", exception);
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
                logger.LogDebug(exception, "Could not close the Kafka portfolio consumer cleanly.");
            }
        }
    }

    private static BoundPolicyReadDocument ReadPolicy(UnderwritingEvent<JsonElement> @event)
    {
        var payload = @event.Payload.Deserialize<PolicyBoundV1>(JsonSerializerOptions.Web);
        if (payload is null || payload.PolicyId <= 0 || payload.QuoteOptionId <= 0
            || payload.BoundLimit <= 0 || string.IsNullOrWhiteSpace(payload.Region)
            || string.IsNullOrWhiteSpace(payload.ClassOfBusiness))
            throw new JsonException("PolicyBound has an invalid portfolio payload.");

        return new BoundPolicyReadDocument(payload.PolicyId, @event.SubmissionId, payload.QuoteOptionId,
            payload.Region, payload.ClassOfBusiness, payload.BoundLimit);
    }
}
