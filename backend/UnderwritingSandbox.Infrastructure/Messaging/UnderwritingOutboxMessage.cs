using System.Diagnostics;
using System.Text.Json;
using UnderwritingSandbox.Application.Events;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class UnderwritingOutboxMessage
{
    public long Id { get; private set; }
    public Guid EventId { get; private set; }
    public string PartitionKey { get; private set; } = "";
    public string Payload { get; private set; } = "";
    public string? TraceParent { get; private set; }
    public string? TraceState { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    private UnderwritingOutboxMessage() { }

    public static UnderwritingOutboxMessage FromEvent<TPayload>(UnderwritingEvent<TPayload> @event)
    {
        // PostgreSQL timestamps have microsecond precision. Use it for the JSON timestamp too.
        var utcTicks = @event.OccurredAt.UtcTicks;
        var occurredAt = new DateTimeOffset(utcTicks - utcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);

        var activity = Activity.Current is { IdFormat: ActivityIdFormat.W3C } current ? current : null;

        return new UnderwritingOutboxMessage
        {
            EventId = @event.EventId,
            PartitionKey = @event.PartitionKey,
            Payload = JsonSerializer.Serialize(@event with { OccurredAt = occurredAt }, JsonSerializerOptions.Web),
            OccurredAt = occurredAt,
            TraceParent = activity?.Id,
            TraceState = activity?.TraceStateString
        };
    }

    internal void MarkPublished(DateTimeOffset publishedAt) => PublishedAt = publishedAt.ToUniversalTime();
}
