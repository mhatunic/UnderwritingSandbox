using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class SanctionsScreeningRule(SanctionsScreening screening) : ISubmissionControl
{
    public string Code => "SANCTIONS_SCREENING";

    public async Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
    {
        if (context.Stage is not (ControlStage.Quote or ControlStage.Bind))
            return [new(SanctionsScreeningControl.Evaluate(context.Stage, [], hasAttestation: false))];

        var unresolved = (await screening.GetHitsAsync(context.Submission))
            .Where(hit => hit.ReviewedAt is null)
            .Select(hit => $"{(hit.PartyKind == "Insured" ? "Insured" : $"Dodatna strana #{hit.PartyId}")} " +
                $"„{hit.PartyName}” → {hit.EntryId} ({hit.EntryName})")
            .ToArray();

        var hasAttestation = context.Stage == ControlStage.Bind && unresolved.Length == 0 &&
            await screening.FindAttestationAsync(context.Submission) is not null;
        return [new(SanctionsScreeningControl.Evaluate(context.Stage, unresolved, hasAttestation))];
    }
}
