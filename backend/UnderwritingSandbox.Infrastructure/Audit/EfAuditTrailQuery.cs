using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Audit;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Audit;

public sealed class EfAuditTrailQuery(UnderwritingDbContext context) : IAuditTrailQuery
{
    public async Task<IReadOnlyList<AuditTrailEntry>?> GetForSubmissionAsync(int submissionId,
        CancellationToken cancellationToken)
    {
        var entries = await context.AuditEntries.AsNoTracking()
            .Where(entry => entry.SubmissionId == submissionId)
            .OrderBy(entry => entry.OccurredAt)
            .ThenBy(entry => entry.Id)
            .Select(entry => new AuditTrailEntry(entry.EventId, entry.SubmissionId, entry.EventType,
                entry.Version, entry.OccurredAt, entry.ActorId, entry.Payload))
            .ToListAsync(cancellationToken);

        if (entries.Count > 0)
            return entries;

        return await context.Submissions.AnyAsync(submission => submission.Id == submissionId, cancellationToken)
            ? entries
            : null;
    }
}
