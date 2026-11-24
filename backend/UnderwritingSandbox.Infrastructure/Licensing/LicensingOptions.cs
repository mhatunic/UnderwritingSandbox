using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Infrastructure.Licensing;

public sealed class LicensingOptions
{
    public const string SectionName = "Licensing";

    public string? DemoUnderwriterLocation { get; init; }
    public List<LicensingLegalEntityOptions?> LegalEntities { get; init; } = [];
    public List<LicensingRuleOptions?> Rules { get; init; } = [];

    public static string NormalizeIdentifier(string value) => value.Trim().ToUpperInvariant();

    public static (string Location, string LegalEntity) NormalizeKey(string location, string legalEntity) =>
        (NormalizeIdentifier(location), NormalizeIdentifier(legalEntity));
}

public sealed class LicensingLegalEntityOptions
{
    public string? Code { get; init; }
    public string? Name { get; init; }
}

public sealed class LicensingRuleOptions
{
    public string? UnderwriterLocation { get; init; }
    public string? LegalEntity { get; init; }
    public LicensingDecision? Decision { get; init; }
}
