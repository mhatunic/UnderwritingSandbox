using System.Text.Json;
using UnderwritingSandbox.Application.Events;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class UnderwritingOutboxMessage
{
    public long Id { get; private set; }
    public Guid EventId { get; private set; }
    public string PartitionKey { get; private set; } = "";
    public string Payload { get; private set; } = "";
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    private UnderwritingOutboxMessage() { }

    public static UnderwritingOutboxMessage FromEvent<TPayload>(UnderwritingEvent<TPayload> @event) => new()
    {
        EventId = @event.EventId,
        PartitionKey = @event.PartitionKey,
        Payload = JsonSerializer.Serialize(@event, JsonSerializerOptions.Web),
        OccurredAt = @event.OccurredAt
    };

    internal void MarkPublished(DateTimeOffset publishedAt) => PublishedAt = publishedAt.ToUniversalTime();
}
