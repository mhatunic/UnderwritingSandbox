using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Controls;

public sealed record ControlContext(
    Submission Submission, string BrokerRegion, ControlStage Stage, Quote? Quote = null,
    QuoteOption? QuoteOption = null, decimal? ProposedOptionLimit = null);
public sealed record ControlCheckResult(ControlResult Result, int? RiskLocationId = null);

public interface ISubmissionControl
{
    string Code { get; }

    Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context);
}
