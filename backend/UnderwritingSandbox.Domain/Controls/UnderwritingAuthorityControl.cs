namespace UnderwritingSandbox.Domain.Controls;

public static class UnderwritingAuthorityControl
{
    public static ControlResult Evaluate(ControlStage stage, decimal quoteLimit, decimal? authorityLimit)
    {
        if (stage is not (ControlStage.Quote or ControlStage.Bind))
            return new(ControlStatus.NotApplicable, "Authority provjera se primjenjuje na Quote i Bind.");

        if (quoteLimit <= 0m)
            return new(ControlStatus.Failed, "Limit quote opcije mora biti veći od nule.");

        if (authorityLimit is null or < 0m)
            return new(ControlStatus.Failed, "Authority limit underwritera nije konfigurisan.");

        if (quoteLimit <= authorityLimit.Value)
            return new(ControlStatus.Passed, "Limit quote opcije je unutar ovlasti underwritera.");

        return stage == ControlStage.Quote
            ? new(ControlStatus.Amber, "Limit prelazi ovlasti underwritera. Pošalji quote na referral.")
            : new(ControlStatus.Failed, "Limit prelazi ovlasti underwritera. Za Bind je potrebno važeće odobrenje.");
    }
}
