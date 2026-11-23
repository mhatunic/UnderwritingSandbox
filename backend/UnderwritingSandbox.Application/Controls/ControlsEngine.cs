using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed record ControlOutcome(string Code, ControlResult Result);

public sealed record ControlsReport(ControlStatus OverallStatus, IReadOnlyList<ControlOutcome> Checks);

public sealed class ControlsEngine(IEnumerable<ISubmissionControl> controls)
{
    public async Task<ControlsReport> EvaluateAsync(ControlContext context)
    {
        var checks = new List<ControlOutcome>();

        foreach (var control in controls)
        {
            var result = await control.EvaluateAsync(context);
            checks.Add(new ControlOutcome(control.Code, result));
        }

        if (checks.Count == 0)
            throw new InvalidOperationException("No submission controls are registered.");

        var overallStatus = ControlStatus.Passed;
        if (checks.Any(check => check.Result.Status == ControlStatus.Failed))
            overallStatus = ControlStatus.Failed;
        else if (checks.Any(check => check.Result.Status == ControlStatus.Amber))
            overallStatus = ControlStatus.Amber;

        return new ControlsReport(overallStatus, checks);
    }
}
