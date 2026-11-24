using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Infrastructure.RiskLocations;

public sealed class RiskLocationCountryOptions
{
    public const string SectionName = "RiskLocationControls";

    public Dictionary<string, ControlStatus> Countries { get; init; } = [];
}

public sealed class ConfiguredRiskLocationCountryLookup(RiskLocationCountryOptions options) : IRiskLocationCountryLookup
{
    private readonly IReadOnlyDictionary<string, ControlStatus> _countries =
        new Dictionary<string, ControlStatus>(options.Countries, StringComparer.OrdinalIgnoreCase);

    public ControlStatus? FindStatus(string countryCode) =>
        _countries.TryGetValue(countryCode, out var status) ? status : null;
}
