namespace UnderwritingSandbox.Domain.Submissions;

public sealed class RiskLocation
{
    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public string Name { get; private set; } = "";
    public string CountryCode { get; private set; } = "";

    private RiskLocation() { }

    internal RiskLocation(string name, string countryCode) => ChangeDetails(name, countryCode);

    internal void ChangeDetails(string name, string countryCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(countryCode);

        var normalizedCountryCode = countryCode.Trim();
        if (!HasValidCountryCode(normalizedCountryCode))
            throw new ArgumentException("Country code must contain two ASCII letters.", nameof(countryCode));

        Name = name.Trim();
        CountryCode = normalizedCountryCode.ToUpperInvariant();
    }

    public static bool HasValidCountryCode(string? countryCode)
    {
        var trimmed = countryCode?.Trim();
        return trimmed is { Length: 2 } && trimmed.All(char.IsAsciiLetter);
    }
}

public sealed record RiskLocationEdit(int? Id, string Name, string CountryCode);
