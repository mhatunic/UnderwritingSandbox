using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public interface IAuthorityReferralStore
{
    Task<AuthorityReferral?> FindLatestAsync(int optionId, string underwriterId, CancellationToken cancellationToken);
    Task<AuthorityReferral?> FindForApprovalAsync(
        int optionId, string underwriterId, int referralId, CancellationToken cancellationToken);
    Task<decimal?> GetApprovedLimitAsync(int optionId, string underwriterId, CancellationToken cancellationToken = default);
    Task<bool> TryAddAsync(AuthorityReferral referral, CancellationToken cancellationToken);
    Task<bool> TrySaveApprovalAsync(CancellationToken cancellationToken);
}
