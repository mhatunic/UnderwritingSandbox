using System.Text.Json;

namespace UnderwritingSandbox.Application.Audit;

public sealed record AuditTrailEntry(
    Guid EventId,
    int SubmissionId,
    string EventType,
    int Version,
    DateTimeOffset OccurredAt,
    string ActorId,
    JsonElement Payload);

public interface IAuditTrailQuery
{
    // Returns null when neither a submission nor retained evidence exists for the ID.
    Task<IReadOnlyList<AuditTrailEntry>?> GetForSubmissionAsync(int submissionId, CancellationToken cancellationToken);
}
