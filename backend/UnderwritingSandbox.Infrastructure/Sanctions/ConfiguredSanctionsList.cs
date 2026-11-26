using UnderwritingSandbox.Application.Sanctions;

namespace UnderwritingSandbox.Infrastructure.Sanctions;

public sealed class ConfiguredSanctionsList(SanctionsOptions options) : ISanctionsList
{
    private readonly ILookup<string, SanctionsListEntry> _entriesByName = options.Entries
        .Select(entry => new SanctionsListEntry(entry!.Id!.Trim(), entry.Name!.Trim()))
        .ToLookup(entry => NormalizeName(entry.Name), StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<SanctionsListEntry> FindMatches(string partyName) =>
        _entriesByName[NormalizeName(partyName)].ToArray();

    private static string NormalizeName(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
