using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Infrastructure.Messaging;

namespace UnderwritingSandbox.Api.Binds;

internal sealed class BindRequestWorker(BindRabbitMqConnection connections, IServiceScopeFactory scopeFactory,
    ILogger<BindRequestWorker> logger, string brokerRegion) : BackgroundService
{
    private const string RetryCountHeader = "bind-retry-count";
    private const string FailureReasonHeader = "bind-failure-reason";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan RecoveryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SubscribeAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested &&
                exception is RabbitMQClientException or IOException or TimeoutException)
            {
                logger.LogWarning(exception, "Bind consumer could not connect or subscribe to RabbitMQ.");
            }

            await Task.Delay(RecoveryDelay, stoppingToken);
        }
    }

    private async Task SubscribeAsync(CancellationToken stoppingToken)
    {
        var connection = await connections.GetAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), stoppingToken);
        await BindRabbitMqTopology.DeclareAsync(channel, stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, stoppingToken);

        var subscriptionEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            subscriptionEnded.TrySetResult();
            return Task.CompletedTask;
        };

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += (_, _) =>
        {
            subscriptionEnded.TrySetResult();
            return Task.CompletedTask;
        };
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await ProcessDeliveryAsync(channel, delivery, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
            catch (Exception exception) when (exception is RabbitMQClientException or IOException or TimeoutException)
            {
                logger.LogWarning(exception, "Bind consumer could not transfer or acknowledge a delivery. Reopening its channel.");
                subscriptionEnded.TrySetResult();
            }
        };

        await channel.BasicConsumeAsync(BindRabbitMqTopology.RequestsQueue, autoAck: false, consumer,
            cancellationToken: stoppingToken);
        await subscriptionEnded.Task.WaitAsync(stoppingToken);
    }

    private async Task ProcessDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery,
        CancellationToken stoppingToken)
    {
        var retryCount = ReadRetryCount(delivery.BasicProperties.Headers);
        BindRequested? message = null;
        try
        {
            message = JsonSerializer.Deserialize<BindRequested>(delivery.Body.Span, JsonOptions);
        }
        catch (JsonException)
        {
            // Invalid JSON cannot become a valid Bind request by retrying it.
        }

        if (message is null || message.BindRequestId <= 0)
        {
            logger.LogWarning("Sending a malformed BindRequested delivery to the DLQ.");
            await TransferAsync(channel, delivery, BindRabbitMqTopology.DeadLetterRoutingKey,
                retryCount ?? 0, "invalid-payload", stoppingToken);
            return;
        }

        var messageId = delivery.BasicProperties.MessageId;
        if (string.IsNullOrWhiteSpace(messageId) || messageId.Length > InboxMessage.MaxMessageIdLength)
        {
            logger.LogWarning("Sending Bind request {BindRequestId} with a missing or invalid MessageId to the DLQ.",
                message.BindRequestId);
            await TransferAsync(channel, delivery, BindRabbitMqTopology.DeadLetterRoutingKey,
                retryCount ?? 0, "invalid-message-id", stoppingToken);
            return;
        }

        if (retryCount is not int attempts)
        {
            logger.LogWarning("Sending Bind request {BindRequestId} with an invalid retry count to the DLQ.",
                message.BindRequestId);
            await TransferAsync(channel, delivery, BindRabbitMqTopology.DeadLetterRoutingKey,
                0, "invalid-retry-count", stoppingToken);
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<ProcessBindRequestHandler>();
            await handler.HandleAsync(message, messageId, brokerRegion, stoppingToken);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            var stages = BindRabbitMqTopology.RetryStages;
            var canRetry = attempts < stages.Count;
            var destination = canRetry ? stages[attempts].RoutingKey : BindRabbitMqTopology.DeadLetterRoutingKey;
            logger.LogError(exception, "Bind request {BindRequestId} failed after {RetryCount} retries. Routing to {Destination}.",
                message.BindRequestId, attempts, destination);
            await TransferAsync(channel, delivery, destination, canRetry ? attempts + 1 : attempts,
                canRetry ? "processing-error" : "retries-exhausted", stoppingToken);
            return;
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
    }

    private static int? ReadRetryCount(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue(RetryCountHeader, out var value))
            return 0;

        return value is int count && count >= 0 && count <= BindRabbitMqTopology.RetryStages.Count ? count : null;
    }

    private static async Task TransferAsync(IChannel channel, BasicDeliverEventArgs delivery, string routingKey,
        int retryCount, string reason, CancellationToken stoppingToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = delivery.BasicProperties.ContentType,
            MessageId = delivery.BasicProperties.MessageId,
            CorrelationId = delivery.BasicProperties.CorrelationId,
            Headers = new Dictionary<string, object?>
            {
                [RetryCountHeader] = retryCount,
                [FailureReasonHeader] = reason
            }
        };

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        deadline.CancelAfter(PublishTimeout);
        try
        {
            await channel.BasicPublishAsync(BindRabbitMqTopology.Exchange, routingKey, mandatory: true,
                basicProperties: properties, body: delivery.Body, cancellationToken: deadline.Token);
        }
        catch (OperationCanceledException exception) when (!stoppingToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException("RabbitMQ did not confirm the Bind message transfer in time.", exception);
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
    }
}
