using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class SanctionsScreeningRule(ISanctionsList sanctionsList) : ISubmissionControl
{
    public string Code => "SANCTIONS_SCREENING";

    public Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
    {
        var hits = new List<string>();
        if (context.Stage is ControlStage.Quote or ControlStage.Bind)
        {
            AddMatches(hits, "Insured", context.Submission.Insured.Name);
            foreach (var party in context.Submission.AdditionalParties)
                AddMatches(hits, $"Dodatna strana #{party.Id}", party.Name);
        }

        return Task.FromResult<IReadOnlyList<ControlCheckResult>>([
            new(SanctionsScreeningControl.Evaluate(context.Stage, hits))]);
    }

    private void AddMatches(List<string> hits, string partyLabel, string partyName)
    {
        foreach (var entry in sanctionsList.FindMatches(partyName))
            hits.Add($"{partyLabel} „{partyName}” → {entry.Id} ({entry.Name})");
    }
}
