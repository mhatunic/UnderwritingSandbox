namespace UnderwritingSandbox.Api.Authority;

internal sealed class UnderwritingAuthorityOptions
{
    public const string SectionName = "UnderwritingAuthority";

    public string? DemoUnderwriterId { get; init; }
    public string? DemoApproverId { get; init; }
    public List<UnderwriterAuthorityOptions> Underwriters { get; init; } = [];
}

internal sealed class UnderwriterAuthorityOptions
{
    public string? Id { get; init; }
    public string? Name { get; init; }
    public decimal? Limit { get; init; }
    public bool CanApprove { get; init; }
}
