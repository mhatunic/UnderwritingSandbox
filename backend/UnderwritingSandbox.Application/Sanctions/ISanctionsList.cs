namespace UnderwritingSandbox.Application.Sanctions;

public sealed record SanctionsListEntry(string Id, string Name);

public interface ISanctionsList
{
    IReadOnlyList<SanctionsListEntry> FindMatches(string partyName);
}
