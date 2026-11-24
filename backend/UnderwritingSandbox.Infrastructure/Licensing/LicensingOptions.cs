using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Infrastructure.Licensing;

public sealed class LicensingOptions
{
    public const string SectionName = "Licensing";

    public List<LicensingRuleOptions?> Rules { get; init; } = [];

    public static (string Location, string LegalEntity) NormalizeKey(string location, string legalEntity) =>
        (location.Trim().ToUpperInvariant(), legalEntity.Trim().ToUpperInvariant());
}

public sealed class LicensingRuleOptions
{
    public string? UnderwriterLocation { get; init; }
    public string? LegalEntity { get; init; }
    public LicensingDecision? Decision { get; init; }
}
