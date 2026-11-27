using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Sanctions;

public interface ISanctionsAttestationStore
{
    Task<DateTimeOffset?> FindAttestedAtAsync(int submissionId, string snapshot, CancellationToken cancellationToken);

    Task AddIfMissingAsync(SanctionsAttestation attestation, CancellationToken cancellationToken);
}
