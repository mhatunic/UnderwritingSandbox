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
            if (rule.Decision is not { } decision || !Enum.IsDefined(decision))
                failures.Add($"{path}:Decision must be Allowed, NotAllowed, or NotApplicable.");

            if (!string.IsNullOrEmpty(location) && !string.IsNullOrEmpty(legalEntity) &&
                !combinations.Add((location.ToUpperInvariant(), legalEntity.ToUpperInvariant())))
            {
                failures.Add($"{path} duplicates the combination '{location}' / '{legalEntity}'.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
