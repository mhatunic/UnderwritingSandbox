using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Sanctions;

public interface ISanctionsFalsePositiveStore
{
    Task<IReadOnlyList<SanctionsFalsePositive>> ListAsync(int submissionId, CancellationToken cancellationToken);

    Task AddIfMissingAsync(SanctionsFalsePositive review, CancellationToken cancellationToken);
}
