using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public interface ILicensingRuleLookup
{
    LicensingDecision? FindDecision(string underwriterLocation, string legalEntity);
}

public sealed class CheckLicensingHandler(ILicensingRuleLookup rules)
{
    public ControlResult Handle(string underwriterLocation, string legalEntity) =>
        LicensingControl.Evaluate(rules.FindDecision(underwriterLocation, legalEntity));
}
