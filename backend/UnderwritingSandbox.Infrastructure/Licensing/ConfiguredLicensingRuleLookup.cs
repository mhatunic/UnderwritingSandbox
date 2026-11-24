using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Infrastructure.Licensing;

public sealed class ConfiguredLicensingRuleLookup(LicensingOptions options) : ILicensingRuleLookup
{
    private readonly IReadOnlyDictionary<(string Location, string LegalEntity), LicensingDecision> _decisions =
        options.Rules.ToDictionary(
            rule => LicensingOptions.NormalizeKey(rule!.UnderwriterLocation!, rule.LegalEntity!),
            rule => rule!.Decision!.Value);

    public LicensingDecision? FindDecision(string underwriterLocation, string legalEntity) =>
        _decisions.TryGetValue(LicensingOptions.NormalizeKey(underwriterLocation, legalEntity), out var decision)
            ? decision
            : null;
}
