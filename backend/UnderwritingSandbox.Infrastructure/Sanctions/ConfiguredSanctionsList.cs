using System.Security.Cryptography;
using System.Text.Json;
using UnderwritingSandbox.Application.Sanctions;

namespace UnderwritingSandbox.Infrastructure.Sanctions;

public sealed class ConfiguredSanctionsList : ISanctionsList
{
    private readonly ILookup<string, SanctionsListEntry> _entriesByName;
    public string Revision { get; }

    public ConfiguredSanctionsList(SanctionsOptions options)
    {
        var entries = options.Entries
            .Select(entry => new SanctionsListEntry(entry!.Id!.Trim().ToUpperInvariant(), entry.Name!.Trim()))
            .OrderBy(entry => entry.Id, StringComparer.Ordinal)
            .ToArray();

        _entriesByName = entries.ToLookup(entry => NormalizeName(entry.Name), StringComparer.OrdinalIgnoreCase);
        Revision = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entries)));
    }

    public IReadOnlyList<SanctionsListEntry> FindMatches(string partyName) =>
        _entriesByName[NormalizeName(partyName)].ToArray();

    private static string NormalizeName(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
