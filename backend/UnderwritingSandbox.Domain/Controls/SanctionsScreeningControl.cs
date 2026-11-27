namespace UnderwritingSandbox.Domain.Controls;

public static class SanctionsScreeningControl
{
    public static ControlResult Evaluate(ControlStage stage, IReadOnlyList<string> hits)
    {
        if (stage is not (ControlStage.Quote or ControlStage.Bind))
            return new(ControlStatus.NotApplicable, "Sanctions provjera se primjenjuje na Quote i Bind.");

        if (hits.Count == 0)
            return new(ControlStatus.Passed, "Nema nerazriješenih podudaranja sa sanctions listom.");

        var status = stage == ControlStage.Bind ? ControlStatus.Failed : ControlStatus.Amber;
        return new(status, $"Potrebno je razriješiti podudaranja: {string.Join("; ", hits)}.");
    }
}
