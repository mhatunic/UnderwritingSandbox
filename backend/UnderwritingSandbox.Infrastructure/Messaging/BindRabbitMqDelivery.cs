using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using UnderwritingSandbox.Application.Binds;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public static class BindRabbitMqDelivery
{
    public const string RetryCountHeader = "bind-retry-count";
    private const string TraceParentHeader = "traceparent";
    private const string TraceStateHeader = "tracestate";
    private const string FailureReasonHeader = "bind-failure-reason";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(5);

    public static BindRequested? ReadRequest(ReadOnlySpan<byte> body)
    {
        try
        {
            var request = JsonSerializer.Deserialize<BindRequested>(body, JsonOptions);
            return request is { BindRequestId: > 0 } ? request : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static bool IsValidMessageId([NotNullWhen(true)] string? messageId) =>
        !string.IsNullOrWhiteSpace(messageId) && messageId.Length <= InboxMessage.MaxMessageIdLength;

    public static Dictionary<string, object?> CreateTraceHeaders(string? traceParent, string? traceState)
    {
        var headers = new Dictionary<string, object?>();
        if (traceParent is not null)
        {
            headers[TraceParentHeader] = traceParent;
            if (!string.IsNullOrEmpty(traceState))
                headers[TraceStateHeader] = traceState;
        }

        return headers;
    }

    public static ActivityContext ReadTraceContext(IDictionary<string, object?>? headers) =>
        ActivityContext.TryParse(ReadStringHeader(headers, TraceParentHeader),
            ReadStringHeader(headers, TraceStateHeader), isRemote: true, out var context) ? context : default;

    private static string? ReadStringHeader(IDictionary<string, object?>? headers, string name)
    {
        if (headers is null || !headers.TryGetValue(name, out var value))
            return null;

        return value switch
        {
            string text => text,
            byte[] bytes => Encoding.UTF8.GetString(bytes),
            _ => null
        };
    }

    public static BasicProperties CreateTransferProperties(IReadOnlyBasicProperties original, int retryCount,
        string? failureReason = null)
    {
        var headers = CreateTraceHeaders(ReadStringHeader(original.Headers, TraceParentHeader),
            ReadStringHeader(original.Headers, TraceStateHeader));
        headers[RetryCountHeader] = retryCount;
        if (failureReason is not null)
            headers[FailureReasonHeader] = failureReason;

        return new BasicProperties
        {
            Persistent = true,
            ContentType = original.ContentType,
            MessageId = original.MessageId,
            CorrelationId = original.CorrelationId,
            Headers = headers
        };
    }

    public static async Task PublishAndAckAsync(IChannel channel, ulong deliveryTag, string routingKey,
        BasicProperties properties, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(PublishTimeout);
        try
        {
            await channel.BasicPublishAsync(BindRabbitMqTopology.Exchange, routingKey, mandatory: true,
                basicProperties: properties, body: body, cancellationToken: deadline.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException("RabbitMQ did not confirm the Bind message transfer in time.", exception);
        }

        await channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken);
    }
}
