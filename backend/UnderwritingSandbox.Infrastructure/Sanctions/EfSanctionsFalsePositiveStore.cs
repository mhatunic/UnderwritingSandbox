using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Sanctions;

public sealed class EfSanctionsFalsePositiveStore(UnderwritingDbContext context) : ISanctionsFalsePositiveStore
{
    public async Task<IReadOnlyList<SanctionsFalsePositive>> ListAsync(int submissionId,
        CancellationToken cancellationToken) =>
        await context.Set<SanctionsFalsePositive>().AsNoTracking()
            .Where(review => review.SubmissionId == submissionId).ToListAsync(cancellationToken);

    public async Task AddIfMissingAsync(SanctionsFalsePositive review, CancellationToken cancellationToken)
    {
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "SanctionsFalsePositives" ("SubmissionId", "PartyKind", "PartyId", "EntryId", "Reason", "ReviewedAt")
            VALUES ({review.SubmissionId}, {review.PartyKind}, {review.PartyId}, {review.EntryId}, {review.Reason}, {review.ReviewedAt})
            ON CONFLICT ("SubmissionId", "PartyKind", "PartyId", "EntryId") DO NOTHING
            """, cancellationToken);
    }
}
