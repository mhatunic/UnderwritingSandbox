using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class MaximumLineSizeRule(IMaximumLineSizeLookup lookup) : ISubmissionControl
{
    public const string RuleCode = "MAXIMUM_LINE_SIZE";

    public string Code => RuleCode;

    public Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
    {
        var optionLimit = context.Stage switch
        {
            ControlStage.Quote => context.ProposedOptionLimit ?? context.QuoteOption?.Limit,
            ControlStage.Bind => context.QuoteOption?.Limit,
            _ => null
        };

        if (optionLimit is null)
            return Task.FromResult<IReadOnlyList<ControlCheckResult>>([]);

        var legalEntity = context.Submission.ProposedInsurerLegalEntityCode;
        var classOfBusiness = context.Submission.ClassOfBusiness;
        var limits = lookup.Find(legalEntity, classOfBusiness);
        var result = limits is null
            ? new ControlResult(ControlStatus.Failed,
                $"Maksimalna linija nije konfigurisana za osiguravača „{legalEntity ?? "nije odabran"}“ i klasu „{classOfBusiness}“.")
            : MaximumLineSizeControl.Evaluate(context.Stage, optionLimit.Value, limits.OwnSharePercent, limits.MaximumLine);

        return Task.FromResult<IReadOnlyList<ControlCheckResult>>([new(result)]);
    }
}
