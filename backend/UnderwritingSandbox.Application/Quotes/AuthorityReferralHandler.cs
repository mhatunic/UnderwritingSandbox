using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public enum AuthorityReferralStatus { Success, Created, NotFound, InvalidLimit, Forbidden, Conflict }

public sealed record AuthorityReferralResult(AuthorityReferralStatus Status,
    AuthorityReferral? Referral = null, string? Message = null);

public sealed record DemoAuthorityReferralQueue(string ApproverId, IReadOnlyList<PendingAuthorityReferral> Referrals);

public sealed class AuthorityReferralHandler(
    IQuoteRepository quotes, IAuthorityReferralStore referrals, IUnderwriterAuthorityProvider authority)
{
    public async Task<DemoAuthorityReferralQueue?> GetPendingAsync(CancellationToken cancellationToken)
    {
        var underwriter = authority.GetUnderwriter();
        var approver = authority.GetApprover();
        if (underwriter is null || approver is not { CanApprove: true } || approver.Id == underwriter.Id)
            return null;

        return new(approver.Id, await referrals.GetPendingAsync(underwriter.Id, cancellationToken));
    }

    public async Task<AuthorityReferralResult> GetAsync(
        int submissionId, int quoteId, int optionId, CancellationToken cancellationToken)
    {
        if (await FindOptionAsync(submissionId, quoteId, optionId, cancellationToken) is null)
            return new(AuthorityReferralStatus.NotFound);

        var underwriter = authority.GetUnderwriter();
        if (underwriter is null)
            return new(AuthorityReferralStatus.Forbidden);

        return new(AuthorityReferralStatus.Success,
            await referrals.FindLatestAsync(optionId, underwriter.Id, cancellationToken));
    }

    public async Task<AuthorityReferralResult> ReferAsync(
        int submissionId, int quoteId, int optionId, CancellationToken cancellationToken)
    {
        var option = await FindOptionAsync(submissionId, quoteId, optionId, cancellationToken);
        if (option is null)
            return new(AuthorityReferralStatus.NotFound);

        var underwriter = authority.GetUnderwriter();
        if (underwriter is null)
            return new(AuthorityReferralStatus.Forbidden);

        if (option.Limit <= underwriter.Limit ||
            await referrals.GetApprovedLimitAsync(option.Id, underwriter.Id, cancellationToken) >= option.Limit)
            return new(AuthorityReferralStatus.Conflict, Message: "Limit opcije je već pokriven ovlastima ili odobrenjem.");

        var referral = new AuthorityReferral(option.Id, underwriter.Id, option.Limit, DateTimeOffset.UtcNow);
        return await referrals.TryAddAsync(referral, cancellationToken)
            ? new(AuthorityReferralStatus.Created, referral)
            : new(AuthorityReferralStatus.Conflict, Message: "Za ovu opciju već postoji referral koji čeka odobrenje.");
    }

    public async Task<AuthorityReferralResult> ApproveAsync(
        int submissionId, int quoteId, int optionId, int referralId, decimal? approvedLimit,
        CancellationToken cancellationToken)
    {
        var option = await FindOptionAsync(submissionId, quoteId, optionId, cancellationToken);
        if (option is null)
            return new(AuthorityReferralStatus.NotFound);

        var underwriter = authority.GetUnderwriter();
        var approver = authority.GetApprover();
        if (underwriter is null || approver is not { CanApprove: true } || approver.Id == underwriter.Id)
            return new(AuthorityReferralStatus.Forbidden);

        var referral = await referrals.FindForApprovalAsync(option.Id, underwriter.Id, referralId, cancellationToken);
        if (referral is null)
            return new(AuthorityReferralStatus.NotFound);

        if (referral.ApprovedAt is not null)
            return new(AuthorityReferralStatus.Conflict, Message: "Ovaj referral je već odobren.");

        if (approvedLimit is not decimal limit || limit < Math.Max(referral.RequestedLimit, option.Limit)
            || limit > AuthorityReferral.MaximumLimit || decimal.Round(limit, 2) != limit)
            return new(AuthorityReferralStatus.InvalidLimit,
                Message: "Odobreni limit mora pokriti zatraženi i trenutni limit opcije i imati najviše dvije decimale.");

        if (limit > approver.Limit)
            return new(AuthorityReferralStatus.Forbidden, Message: "Odobreni iznos prelazi ovlasti approvera.");

        referral.Approve(approver.Id, limit, DateTimeOffset.UtcNow);
        return await referrals.TrySaveApprovalAsync(cancellationToken)
            ? new(AuthorityReferralStatus.Success, referral)
            : new(AuthorityReferralStatus.Conflict, Message: "Referral je u međuvremenu odobren. Osvježi podatke.");
    }

    private async Task<QuoteOption?> FindOptionAsync(
        int submissionId, int quoteId, int optionId, CancellationToken cancellationToken)
    {
        var quote = await quotes.FindAsync(submissionId, quoteId, cancellationToken);
        return quote?.Options.SingleOrDefault(option => option.Id == optionId);
    }
}
