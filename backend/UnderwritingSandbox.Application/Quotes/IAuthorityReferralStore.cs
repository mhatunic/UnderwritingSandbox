using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public sealed record PendingAuthorityReferral(int Id, int SubmissionId, int QuoteId, int QuoteOptionId,
    string InsuredName, string UnderwriterId, decimal RequestedLimit, decimal CurrentLimit, DateTimeOffset RequestedAt);

public interface IAuthorityReferralStore
{
    Task<IReadOnlyList<PendingAuthorityReferral>> GetPendingAsync(string underwriterId, CancellationToken cancellationToken);
    Task<AuthorityReferral?> FindLatestAsync(int optionId, string underwriterId, CancellationToken cancellationToken);
    Task<AuthorityReferral?> FindForApprovalAsync(
        int optionId, string underwriterId, int referralId, CancellationToken cancellationToken);
    Task<decimal?> GetApprovedLimitAsync(int optionId, string underwriterId, CancellationToken cancellationToken = default);
    Task<bool> TryAddAsync(AuthorityReferral referral, CancellationToken cancellationToken);
    Task<bool> TrySaveApprovalAsync(CancellationToken cancellationToken);
}
