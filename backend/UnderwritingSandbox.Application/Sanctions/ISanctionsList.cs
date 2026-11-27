namespace UnderwritingSandbox.Application.Sanctions;

public sealed record SanctionsListEntry(string Id, string Name);

public interface ISanctionsList
{
    string Revision { get; }

    IReadOnlyList<SanctionsListEntry> FindMatches(string partyName);
}
