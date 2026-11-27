using Microsoft.Extensions.Options;
using UnderwritingSandbox.Infrastructure.Sanctions;

namespace UnderwritingSandbox.Api.Sanctions;

internal sealed class SanctionsOptionsValidator : IValidateOptions<SanctionsOptions>
{
    public ValidateOptionsResult Validate(string? name, SanctionsOptions options)
    {
        if (options.Entries is not { Count: > 0 })
            return ValidateOptionsResult.Fail("Sanctions:Entries must contain at least one synthetic entry.");

        var failures = new List<string>();
        var entryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < options.Entries.Count; index++)
        {
            var entry = options.Entries[index];
            var path = $"Sanctions:Entries:{index}";

            if (string.IsNullOrWhiteSpace(entry?.Id))
                failures.Add($"{path}:Id is required.");
            else if (!entryIds.Add(entry.Id.Trim()))
                failures.Add($"{path}:Id duplicates an existing sanctions entry.");

            if (string.IsNullOrWhiteSpace(entry?.Name))
                failures.Add($"{path}:Name is required.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
