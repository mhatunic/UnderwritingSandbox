using System.Diagnostics;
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
        ActivityContext.TryParse(message.TraceParent, message.TraceState, isRemote: false, out var parent);
        using var activity = BindTelemetry.Source.StartActivity("bind.requested publish", ActivityKind.Producer, parent);
        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.destination.name", BindRabbitMqTopology.Exchange);
        activity?.SetTag("messaging.message.id", message.MessageId);
        activity?.SetTag("underwriting.bind.request_id", message.BindRequestId);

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
                MessageId = message.MessageId,
                Headers = BindRabbitMqDelivery.CreateTraceHeaders(activity?.Id ?? message.TraceParent,
                    activity?.TraceStateString ?? message.TraceState)
            };
            await channel.BasicPublishAsync(BindRabbitMqTopology.Exchange, BindRabbitMqTopology.RequestedRoutingKey,
                mandatory: true, basicProperties: properties, body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: timeout.Token);
            logger.LogInformation("Published Bind request {BindRequestId} to RabbitMQ.", message.BindRequestId);
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested &&
            exception is RabbitMQClientException or IOException or TimeoutException or OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogWarning(exception, "RabbitMQ publish was not confirmed for Bind request {BindRequestId}.",
                message.BindRequestId);
            return false;
        }
    }
}
