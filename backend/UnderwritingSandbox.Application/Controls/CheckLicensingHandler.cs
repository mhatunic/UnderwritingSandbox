using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public interface ILicensingRuleLookup
{
    LicensingDecision? FindDecision(string underwriterLocation, string legalEntity);
}

public sealed class CheckLicensingHandler(ILicensingRuleLookup rules)
{
    public ControlResult Handle(string? underwriterLocation, string? legalEntity)
    {
        if (string.IsNullOrWhiteSpace(legalEntity))
            return new(ControlStatus.Failed, "Na submissionu nije naveden predloženi osiguravač.");

        if (string.IsNullOrWhiteSpace(underwriterLocation))
            return new(ControlStatus.Failed, "Lokacija underwritera nije evidentirana.");

        return LicensingControl.Evaluate(rules.FindDecision(underwriterLocation, legalEntity));
    }
}
