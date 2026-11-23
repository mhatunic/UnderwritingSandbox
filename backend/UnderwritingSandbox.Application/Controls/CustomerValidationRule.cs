using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class CustomerValidationRule : ISubmissionControl
{
    public string Code => "CUSTOMER_VALIDATION";

    public Task<ControlResult> EvaluateAsync(ControlContext context) =>
        Task.FromResult(CustomerValidationControl.Evaluate(
            context.Submission.Insured.VerificationStatus, context.Stage));
}
