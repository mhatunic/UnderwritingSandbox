using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Application.Controls;

public sealed record ControlContext(Submission Submission, string BrokerRegion, ControlStage Stage);

public interface ISubmissionControl
{
    string Code { get; }

    Task<ControlResult> EvaluateAsync(ControlContext context);
}
