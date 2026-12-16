using System.Text.Json;

namespace UnderwritingSandbox.Infrastructure.Audit;

public sealed class AuditEntry
{
    public long Id { get; private set; }
    public Guid EventId { get; private set; }
    public int SubmissionId { get; private set; }
    public string EventType { get; private set; } = null!;
    public int Version { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public string ActorId { get; private set; } = null!;
    public JsonElement Payload { get; private set; }

    private AuditEntry() { }
}
