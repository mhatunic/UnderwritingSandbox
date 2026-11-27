namespace UnderwritingSandbox.Domain.Controls;

public static class SanctionsScreeningControl
{
    public static ControlResult Evaluate(ControlStage stage, IReadOnlyList<string> hits, bool hasAttestation)
    {
        if (stage is not (ControlStage.Quote or ControlStage.Bind))
            return new(ControlStatus.NotApplicable, "Sanctions provjera se primjenjuje na Quote i Bind.");

        if (hits.Count > 0)
        {
            var status = stage == ControlStage.Bind ? ControlStatus.Failed : ControlStatus.Amber;
            return new(status, $"Potrebno je razriješiti podudaranja: {string.Join("; ", hits)}.");
        }

        if (stage == ControlStage.Bind)
            return hasAttestation
                ? new(ControlStatus.Passed, "Sanctions provjera je potvrđena i nema nerazriješenih podudaranja.")
                : new(ControlStatus.Failed, "Prije Binda potvrdi pregled trenutne sanctions provjere.");

        return new(ControlStatus.Passed, "Nema nerazriješenih podudaranja sa sanctions listom.");
    }
}
