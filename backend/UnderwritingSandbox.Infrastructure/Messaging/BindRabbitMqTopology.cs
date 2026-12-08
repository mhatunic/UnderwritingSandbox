using RabbitMQ.Client;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public static class BindRabbitMqTopology
{
    public const string Exchange = "underwriting.bind";
    public const string RequestsQueue = "bind-requests";
    public const string RequestedRoutingKey = "bind.requested";

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(RequestsQueue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(RequestsQueue, Exchange, RequestedRoutingKey,
            cancellationToken: cancellationToken);
    }
}
