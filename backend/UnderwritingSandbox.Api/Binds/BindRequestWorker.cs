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
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan RecoveryDelay = TimeSpan.FromSeconds(2);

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
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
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
                logger.LogWarning(exception, "Bind consumer could not acknowledge a delivery. Reopening its channel.");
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
            logger.LogWarning("Rejecting a malformed BindRequested delivery.");
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, stoppingToken);
            return;
        }

        var messageId = delivery.BasicProperties.MessageId;
        if (string.IsNullOrWhiteSpace(messageId) || messageId.Length > InboxMessage.MaxMessageIdLength)
        {
            logger.LogWarning("Rejecting Bind request {BindRequestId} with a missing or invalid MessageId.",
                message.BindRequestId);
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, stoppingToken);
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
            logger.LogError(exception, "Bind request {BindRequestId} could not be processed.", message.BindRequestId);
            await Task.Delay(RecoveryDelay, stoppingToken);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, stoppingToken);
            return;
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
    }
}
