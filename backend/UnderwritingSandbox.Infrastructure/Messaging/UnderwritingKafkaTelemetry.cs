using System.Diagnostics;
using System.Text;
using Confluent.Kafka;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public static class UnderwritingKafkaTelemetry
{
    public const string SourceName = "UnderwritingSandbox.Kafka";
    public static readonly ActivitySource Source = new(SourceName);

    private const string TraceParentHeader = "traceparent";
    private const string TraceStateHeader = "tracestate";

    public static Headers? CreateHeaders(string? traceParent, string? traceState)
    {
        if (string.IsNullOrEmpty(traceParent))
            return null;

        var headers = new Headers { { TraceParentHeader, Encoding.UTF8.GetBytes(traceParent) } };
        if (!string.IsNullOrEmpty(traceState))
            headers.Add(TraceStateHeader, Encoding.UTF8.GetBytes(traceState));

        return headers;
    }

    public static Activity? StartProcessing(ConsumeResult<string, string> record, string groupId)
    {
        var headers = record.Message.Headers;
        ActivityContext.TryParse(ReadHeader(headers, TraceParentHeader), ReadHeader(headers, TraceStateHeader),
            isRemote: true, out var parent);
        var activity = Source.StartActivity("underwriting event process", ActivityKind.Consumer, parent);
        activity?.SetTag("messaging.system", "kafka");
        activity?.SetTag("messaging.destination.name", record.Topic);
        activity?.SetTag("messaging.consumer.group.name", groupId);
        return activity;
    }

    private static string? ReadHeader(Headers? headers, string name) =>
        headers is not null && headers.TryGetLastBytes(name, out var bytes) && bytes is not null
            ? Encoding.UTF8.GetString(bytes)
            : null;
}
