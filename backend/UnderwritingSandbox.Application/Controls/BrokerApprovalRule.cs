using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class BrokerApprovalRule(CheckBrokerHandler handler) : ISubmissionControl
{
    public string Code => "BROKER_APPROVAL";

    public Task<ControlResult> EvaluateAsync(ControlContext context) =>
        handler.HandleAsync(context.Submission.BrokerId, context.BrokerRegion, context.Stage);
}
