namespace UnderwritingSandbox.Infrastructure.Sanctions;

public sealed class SanctionsOptions
{
    public const string SectionName = "Sanctions";

    public List<SanctionsEntryOptions?> Entries { get; init; } = [];
}

public sealed class SanctionsEntryOptions
{
    public string? Id { get; init; }
    public string? Name { get; init; }
}
