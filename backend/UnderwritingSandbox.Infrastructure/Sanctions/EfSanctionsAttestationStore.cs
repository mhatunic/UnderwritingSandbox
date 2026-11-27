using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Sanctions;

public sealed class EfSanctionsAttestationStore(UnderwritingDbContext context) : ISanctionsAttestationStore
{
    public Task<DateTimeOffset?> FindAttestedAtAsync(int submissionId, string snapshot,
        CancellationToken cancellationToken) =>
        context.Set<SanctionsAttestation>()
            .Where(attestation => attestation.SubmissionId == submissionId && attestation.Snapshot == snapshot)
            .Select(attestation => (DateTimeOffset?)attestation.AttestedAt)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task AddIfMissingAsync(SanctionsAttestation attestation, CancellationToken cancellationToken)
    {
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "SanctionsAttestations" ("SubmissionId", "Snapshot", "AttestedAt")
            VALUES ({attestation.SubmissionId}, {attestation.Snapshot}, {attestation.AttestedAt})
            ON CONFLICT ("SubmissionId", "Snapshot") DO NOTHING
            """, cancellationToken);
    }
}
