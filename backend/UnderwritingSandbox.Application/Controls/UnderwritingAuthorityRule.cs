using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public interface IUnderwriterAuthorityLimitProvider
{
    decimal? GetLimit();
}

public sealed class UnderwritingAuthorityRule(IUnderwriterAuthorityLimitProvider authority) : ISubmissionControl
{
    public string Code => "UNDERWRITING_AUTHORITY";

    public Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
    {
        if (context.Quote is null || context.Stage is not (ControlStage.Quote or ControlStage.Bind))
            return Task.FromResult<IReadOnlyList<ControlCheckResult>>([]);

        var result = context.QuoteOption is { } option
            ? UnderwritingAuthorityControl.Evaluate(context.Stage, option.Limit, authority.GetLimit())
            : new ControlResult(ControlStatus.Failed, "Odaberi quote opciju za provjeru ovlasti.");

        return Task.FromResult<IReadOnlyList<ControlCheckResult>>([new(result)]);
    }
}
