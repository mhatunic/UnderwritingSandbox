using UnderwritingSandbox.Application.Controls;

namespace UnderwritingSandbox.Application.Events;

public static class ControlsEvaluatedEvent
{
    public static UnderwritingEvent<ControlsEvaluatedV1> Create(ControlContext context, ControlsReport report,
        string actorId, DateTimeOffset occurredAt, int? bindRequestId = null)
    {
        var checks = report.Checks.Select(check => new ControlOutcomeV1(
            check.Code, check.Result.Status.ToString(), check.Result.Message, check.RiskLocationId)).ToArray();
        var payload = new ControlsEvaluatedV1(context.Stage.ToString(), context.Quote?.Id, context.QuoteOption?.Id,
            bindRequestId, report.OverallStatus.ToString(), checks);

        return new UnderwritingEvent<ControlsEvaluatedV1>(Guid.NewGuid(), UnderwritingEventTypes.ControlsEvaluated,
            context.Submission.Id, occurredAt, actorId, payload);
    }
}
