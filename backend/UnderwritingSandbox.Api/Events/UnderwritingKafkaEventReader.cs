using System.Text.Json;
using Confluent.Kafka;
using UnderwritingSandbox.Application.Events;

namespace UnderwritingSandbox.Api.Events;

internal static class UnderwritingKafkaEventReader
{
    public static UnderwritingEvent<JsonElement> Read(Message<string, string> message)
    {
        if (message.Value is null)
            throw new JsonException("The underwriting event is missing its JSON value.");

        using var document = JsonDocument.Parse(message.Value);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1)
            throw new JsonException("Unsupported underwriting event version. Expected version 1.");

        var @event = root.Deserialize<UnderwritingEvent<JsonElement>>(JsonSerializerOptions.Web);
        if (@event is null || @event.EventId == Guid.Empty || @event.SubmissionId <= 0
            || @event.OccurredAt == default || string.IsNullOrWhiteSpace(@event.EventType)
            || string.IsNullOrWhiteSpace(@event.ActorId) || @event.Payload.ValueKind != JsonValueKind.Object
            || message.Key != @event.PartitionKey)
            throw new JsonException("The underwriting event has an invalid envelope or partition key.");

        return @event;
    }
}
