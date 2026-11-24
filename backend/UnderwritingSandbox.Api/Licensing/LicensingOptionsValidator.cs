using Microsoft.Extensions.Options;
using UnderwritingSandbox.Infrastructure.Licensing;

namespace UnderwritingSandbox.Api.Licensing;

internal sealed class LicensingOptionsValidator : IValidateOptions<LicensingOptions>
{
    public ValidateOptionsResult Validate(string? name, LicensingOptions options)
    {
        if (options.Rules is not { Count: > 0 })
            return ValidateOptionsResult.Fail("Licensing:Rules must contain at least one rule.");

        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.DemoUnderwriterLocation))
            failures.Add("Licensing:DemoUnderwriterLocation is required.");

        var legalEntityCodes = new HashSet<string>();
        if (options.LegalEntities is not { Count: > 0 })
            return ValidateOptionsResult.Fail("Licensing:LegalEntities must contain at least one legal entity.");

        for (var index = 0; index < options.LegalEntities.Count; index++)
        {
            var entry = options.LegalEntities[index];
            var path = $"Licensing:LegalEntities:{index}";

            if (string.IsNullOrWhiteSpace(entry?.Code))
                failures.Add($"{path}:Code is required.");
            else if (!legalEntityCodes.Add(LicensingOptions.NormalizeIdentifier(entry.Code)))
                failures.Add($"{path}:Code duplicates an existing legal entity.");

            if (string.IsNullOrWhiteSpace(entry?.Name))
                failures.Add($"{path}:Name is required.");
        }

        var combinations = new HashSet<(string Location, string LegalEntity)>();

        for (var index = 0; index < options.Rules.Count; index++)
        {
            var rule = options.Rules[index];
            var path = $"Licensing:Rules:{index}";
            if (rule is null)
            {
                failures.Add($"{path} must contain a licensing rule.");
                continue;
            }

            var location = rule.UnderwriterLocation?.Trim();
            var legalEntity = rule.LegalEntity?.Trim();

            if (string.IsNullOrEmpty(location))
                failures.Add($"{path}:UnderwriterLocation is required.");
            if (string.IsNullOrEmpty(legalEntity))
                failures.Add($"{path}:LegalEntity is required.");
            else if (!legalEntityCodes.Contains(LicensingOptions.NormalizeIdentifier(legalEntity)))
                failures.Add($"{path}:LegalEntity must refer to a code in Licensing:LegalEntities.");
            if (rule.Decision is not { } decision || !Enum.IsDefined(decision))
                failures.Add($"{path}:Decision must be Allowed, NotAllowed, or NotApplicable.");

            if (!string.IsNullOrEmpty(location) && !string.IsNullOrEmpty(legalEntity) &&
                !combinations.Add(LicensingOptions.NormalizeKey(location, legalEntity)))
            {
                failures.Add($"{path} duplicates the combination '{location}' / '{legalEntity}'.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
