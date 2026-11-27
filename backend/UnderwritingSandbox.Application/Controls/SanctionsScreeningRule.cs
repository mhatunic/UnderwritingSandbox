using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class SanctionsScreeningRule(SanctionsScreening screening) : ISubmissionControl
{
    public string Code => "SANCTIONS_SCREENING";

    public async Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
    {
        if (context.Stage is not (ControlStage.Quote or ControlStage.Bind))
            return [new(SanctionsScreeningControl.Evaluate(context.Stage, []))];

        var unresolved = (await screening.GetHitsAsync(context.Submission))
            .Where(hit => hit.ReviewedAt is null)
            .Select(hit => $"{(hit.PartyKind == "Insured" ? "Insured" : $"Dodatna strana #{hit.PartyId}")} " +
                $"„{hit.PartyName}” → {hit.EntryId} ({hit.EntryName})")
            .ToArray();

        return [new(SanctionsScreeningControl.Evaluate(context.Stage, unresolved))];
    }
}
