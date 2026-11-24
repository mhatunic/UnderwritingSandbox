namespace UnderwritingSandbox.Domain.Controls;

public static class BrokerApprovalControl
{
    public static ControlResult Evaluate(
        bool brokerExists, bool? isApproved, string region, ControlStage stage)
    {
        if (!brokerExists)
            return new(ControlStatus.Failed, "Broker nije pronađen u evidenciji.");

        if (stage is not (ControlStage.Quote or ControlStage.Bind or ControlStage.Nbi))
            return new(ControlStatus.Failed, "Nepoznata faza provjere.");

        if (string.IsNullOrWhiteSpace(region))
            return new(ControlStatus.Failed, "Region provjere nije definisan.");

        if (isApproved is null)
            return new(ControlStatus.Failed, "Approval za odabrani region nije evidentiran.");

        if (isApproved.Value)
            return new(ControlStatus.Passed, "Broker je odobren za odabrani region.");

        if ((stage is ControlStage.Quote or ControlStage.Nbi) &&
            string.Equals(region.Trim(), "EUROPE", StringComparison.OrdinalIgnoreCase))
            return new(ControlStatus.Amber,
                "Broker nije odobren za Europe. Potrebna je provjera prije nastavka prema bindu.");

        return new(ControlStatus.Failed, "Broker nije odobren. Nastavak nije dozvoljen u ovoj fazi.");
    }
}
