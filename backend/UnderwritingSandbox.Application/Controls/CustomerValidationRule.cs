using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class CustomerValidationRule : ISubmissionControl
{
    public string Code => "CUSTOMER_VALIDATION";

    public Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context) =>
        Task.FromResult<IReadOnlyList<ControlCheckResult>>([new(CustomerValidationControl.Evaluate(
            context.Submission.Insured.VerificationStatus, context.Stage))]);
}
