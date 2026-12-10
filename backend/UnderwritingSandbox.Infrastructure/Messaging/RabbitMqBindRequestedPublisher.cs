using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class RabbitMqBindRequestedPublisher(BindRabbitMqConnection connections,
    ILogger<RabbitMqBindRequestedPublisher> logger)
{
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(5);

    public async Task<bool> TryPublishAsync(BindOutboxMessage message, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PublishTimeout);

        try
        {
            var connection = await connections.GetAsync(timeout.Token);
            await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(
                publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), timeout.Token);
            await BindRabbitMqTopology.DeclareAsync(channel, timeout.Token);

            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                MessageId = message.MessageId
            };
            await channel.BasicPublishAsync(BindRabbitMqTopology.Exchange, BindRabbitMqTopology.RequestedRoutingKey,
                mandatory: true, basicProperties: properties, body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: timeout.Token);
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested &&
            exception is RabbitMQClientException or IOException or TimeoutException or OperationCanceledException)
        {
            logger.LogWarning(exception, "RabbitMQ publish was not confirmed for Bind request {BindRequestId}.",
                message.BindRequestId);
            return false;
        }
    }
}
