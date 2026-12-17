namespace UnderwritingSandbox.Infrastructure.MaximumLineSize;

public sealed class MaximumLineSizeOptions
{
    public const string SectionName = "MaximumLineSize";

    public List<MaximumLineSizeRuleOptions?> Rules { get; init; } = [];

    public static (string LegalEntity, string ClassOfBusiness) NormalizeKey(string legalEntity, string classOfBusiness) =>
        (legalEntity.Trim().ToUpperInvariant(), classOfBusiness.Trim().ToUpperInvariant());
}

public sealed class MaximumLineSizeRuleOptions
{
    public string? LegalEntity { get; init; }
    public string? ClassOfBusiness { get; init; }
    public decimal? OwnSharePercent { get; init; }
    public decimal? MaximumLine { get; init; }
}
