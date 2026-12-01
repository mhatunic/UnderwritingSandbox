using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed class EfAuthorityReferralStore(UnderwritingDbContext context) : IAuthorityReferralStore
{
    internal const string PendingIndex = "UX_AuthorityReferrals_Pending";

    public Task<AuthorityReferral?> FindLatestAsync(int optionId, string underwriterId, CancellationToken cancellationToken) =>
        ForOption(optionId, underwriterId).AsNoTracking().OrderByDescending(referral => referral.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<AuthorityReferral?> FindForApprovalAsync(
        int optionId, string underwriterId, int referralId, CancellationToken cancellationToken) =>
        ForOption(optionId, underwriterId).AsTracking()
            .SingleOrDefaultAsync(referral => referral.Id == referralId, cancellationToken);

    public Task<decimal?> GetApprovedLimitAsync(int optionId, string underwriterId, CancellationToken cancellationToken) =>
        ForOption(optionId, underwriterId).Where(referral => referral.ApprovedAt != null)
            .MaxAsync(referral => referral.ApprovedLimit, cancellationToken);

    public async Task<bool> TryAddAsync(AuthorityReferral referral, CancellationToken cancellationToken)
    {
        context.AuthorityReferrals.Add(referral);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: PendingIndex })
        {
            return false;
        }
    }

    public async Task<bool> TrySaveApprovalAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private IQueryable<AuthorityReferral> ForOption(int optionId, string underwriterId) =>
        context.AuthorityReferrals.Where(referral =>
            referral.QuoteOptionId == optionId && referral.UnderwriterId == underwriterId);
}
