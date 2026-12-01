using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class QuotePricingRule : ISubmissionControl
{
    public string Code => "QUOTE_PRICING";

    public Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context) =>
        Task.FromResult<IReadOnlyList<ControlCheckResult>>(context.Stage == ControlStage.Bind
            ? [new(QuotePricingControl.Evaluate(context.Quote))]
            : []);
}
