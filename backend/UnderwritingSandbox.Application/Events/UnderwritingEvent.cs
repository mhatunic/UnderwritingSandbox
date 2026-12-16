using System.Globalization;
using System.Text.Json.Serialization;

namespace UnderwritingSandbox.Application.Events;

public sealed record UnderwritingEvent<TPayload>(
    Guid EventId,
    string EventType,
    int SubmissionId,
    DateTimeOffset OccurredAt,
    string ActorId,
    TPayload Payload)
{
    public int Version => 1;

    [JsonIgnore]
    public string PartitionKey => SubmissionId.ToString(CultureInfo.InvariantCulture);
}

public static class UnderwritingEventTypes
{
    public const string SubmissionCreated = "SubmissionCreated";
    public const string QuoteIssued = "QuoteIssued";
    public const string ControlsEvaluated = "ControlsEvaluated";
    public const string PolicyBound = "PolicyBound";
}
