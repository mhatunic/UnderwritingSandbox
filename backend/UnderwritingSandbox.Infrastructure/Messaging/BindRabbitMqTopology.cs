using RabbitMQ.Client;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public static class BindRabbitMqTopology
{
    public const string Exchange = "underwriting.bind";
    public const string RequestsQueue = "bind-requests";
    public const string RequestedRoutingKey = "bind.requested";
    public const string DeadLetterQueue = "bind-requests.dlq";
    public const string DeadLetterRoutingKey = "bind.dead";

    public static IReadOnlyList<(string Queue, string RoutingKey, int DelayMilliseconds)> RetryStages { get; } =
    [
        ("bind-requests.retry.1", "bind.retry.1", 2_000),
        ("bind-requests.retry.2", "bind.retry.2", 5_000),
        ("bind-requests.retry.3", "bind.retry.3", 15_000)
    ];

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(RequestsQueue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(RequestsQueue, Exchange, RequestedRoutingKey,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(DeadLetterQueue, Exchange, DeadLetterRoutingKey,
            cancellationToken: cancellationToken);

        foreach (var (queue, routingKey, delayMilliseconds) in RetryStages)
        {
            var arguments = new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-message-ttl"] = delayMilliseconds,
                ["x-dead-letter-exchange"] = Exchange,
                ["x-dead-letter-routing-key"] = RequestedRoutingKey,
                ["x-dead-letter-strategy"] = "at-least-once",
                ["x-overflow"] = "reject-publish"
            };
            await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
                arguments: arguments, cancellationToken: cancellationToken);
            await channel.QueueBindAsync(queue, Exchange, routingKey, cancellationToken: cancellationToken);
        }
    }
}
