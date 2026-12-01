using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class UnderwritingAuthorityRule(
    IUnderwriterAuthorityProvider authority, IAuthorityReferralStore referrals) : ISubmissionControl
{
    public string Code => "UNDERWRITING_AUTHORITY";

    public async Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
    {
        if (context.Quote is null || context.Stage is not (ControlStage.Quote or ControlStage.Bind))
            return [];

        if (context.QuoteOption is not { } option)
            return [new(new ControlResult(ControlStatus.Failed, "Odaberi quote opciju za provjeru ovlasti."))];

        var underwriter = authority.GetUnderwriter();
        var approvedLimit = underwriter is not null && option.Limit > underwriter.Limit
            ? await referrals.GetApprovedLimitAsync(option.Id, underwriter.Id)
            : null;

        return [new(UnderwritingAuthorityControl.Evaluate(context.Stage, option.Limit, underwriter?.Limit, approvedLimit))];
    }
}
