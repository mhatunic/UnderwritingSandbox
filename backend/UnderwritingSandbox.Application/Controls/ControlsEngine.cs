using Microsoft.Extensions.Logging;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed record ControlOutcome(string Code, ControlResult Result, int? RiskLocationId);

public sealed record ControlsReport(ControlStatus OverallStatus, IReadOnlyList<ControlOutcome> Checks);

public sealed class ControlsEngine(
    IEnumerable<ISubmissionControl> controls,
    ILogger<ControlsEngine> logger)
{
    public async Task<ControlsReport> EvaluateAsync(
        ControlContext context, CancellationToken cancellationToken = default)
    {
        var checks = new List<ControlOutcome>();

        foreach (var control in controls)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var code = control.Code;
            try
            {
                var results = await control.EvaluateAsync(context);
                checks.AddRange(results.Select(result => new ControlOutcome(code, result.Result, result.RiskLocationId)));
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Control {ControlCode} failed for submission {SubmissionId}.",
                    code, context.Submission.Id);
                checks.Add(new ControlOutcome(code, new ControlResult(ControlStatus.Failed,
                    "Kontrolu trenutno nije moguće završiti. Pokušajte ponovo."), null));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (checks.Count == 0)
            throw new InvalidOperationException("No submission controls are registered.");

        var overallStatus = ControlStatus.Passed;
        if (checks.Any(check => check.Result.Status == ControlStatus.Failed))
            overallStatus = ControlStatus.Failed;
        else if (checks.Any(check => check.Result.Status == ControlStatus.Amber))
            overallStatus = ControlStatus.Amber;
        else if (checks.All(check => check.Result.Status == ControlStatus.NotApplicable))
            overallStatus = ControlStatus.NotApplicable;

        return new ControlsReport(overallStatus, checks);
    }
}
