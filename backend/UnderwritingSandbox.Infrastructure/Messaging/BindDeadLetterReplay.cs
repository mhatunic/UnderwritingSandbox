using RabbitMQ.Client;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public abstract record BindDeadLetterReplayResult
{
    public sealed record Empty : BindDeadLetterReplayResult;
    public sealed record NoReplayableMessage : BindDeadLetterReplayResult;
    public sealed record Replayed(int BindRequestId, string MessageId) : BindDeadLetterReplayResult;
}

public sealed class BindDeadLetterReplay(BindRabbitMqConnection connections)
{
    public async Task<BindDeadLetterReplayResult> ReplayNextAsync(CancellationToken cancellationToken)
    {
        var connection = await connections.GetAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), cancellationToken);
        await BindRabbitMqTopology.DeclareAsync(channel, cancellationToken);

        var delivery = await channel.BasicGetAsync(BindRabbitMqTopology.DeadLetterQueue, autoAck: false, cancellationToken);
        if (delivery is null)
            return new BindDeadLetterReplayResult.Empty();

        var remaining = delivery.MessageCount;
        while (delivery is not null)
        {
            var request = BindRabbitMqDelivery.ReadRequest(delivery.Body.Span);
            var messageId = delivery.BasicProperties.MessageId;
            if (request is not null && BindRabbitMqDelivery.IsValidMessageId(messageId))
            {
                var properties = BindRabbitMqDelivery.CreateTransferProperties(delivery.BasicProperties, retryCount: 0);
                await BindRabbitMqDelivery.PublishAndAckAsync(channel, delivery.DeliveryTag,
                    BindRabbitMqTopology.RequestedRoutingKey, properties, delivery.Body, cancellationToken);
                return new BindDeadLetterReplayResult.Replayed(request.BindRequestId, messageId);
            }

            // Skipped deliveries are still unacknowledged and return to the DLQ when this channel closes.
            if (remaining == 0)
                break;

            remaining--;
            delivery = await channel.BasicGetAsync(BindRabbitMqTopology.DeadLetterQueue, autoAck: false, cancellationToken);
        }

        return new BindDeadLetterReplayResult.NoReplayableMessage();
    }
}
