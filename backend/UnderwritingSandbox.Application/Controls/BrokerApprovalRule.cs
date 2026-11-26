namespace UnderwritingSandbox.Application.Controls;

public sealed class BrokerApprovalRule(CheckBrokerHandler handler) : ISubmissionControl
{
    public string Code => "BROKER_APPROVAL";

    public async Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context) =>
        [new(await handler.HandleAsync(context.Submission.BrokerId, context.BrokerRegion, context.Stage))];
}
