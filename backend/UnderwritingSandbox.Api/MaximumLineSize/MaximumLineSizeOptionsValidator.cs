using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Licensing;
using UnderwritingSandbox.Infrastructure.MaximumLineSize;

namespace UnderwritingSandbox.Api.MaximumLineSize;

internal sealed class MaximumLineSizeOptionsValidator(IInsurerLegalEntityCatalog legalEntities)
    : IValidateOptions<MaximumLineSizeOptions>
{
    public ValidateOptionsResult Validate(string? name, MaximumLineSizeOptions options)
    {
        const string rulesPath = MaximumLineSizeOptions.SectionName + ":Rules";
        if (options.Rules is not { Count: > 0 })
            return ValidateOptionsResult.Fail($"{rulesPath} must contain at least one rule.");

        var failures = new List<string>();
        var combinations = new HashSet<(string LegalEntity, string ClassOfBusiness)>();

        for (var index = 0; index < options.Rules.Count; index++)
        {
            var rule = options.Rules[index];
            var path = $"{rulesPath}:{index}";
            if (rule is null)
            {
                failures.Add($"{path} must contain a maximum line size rule.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(rule.LegalEntity))
                failures.Add($"{path}:LegalEntity is required.");
            else if (legalEntities.Find(rule.LegalEntity) is null)
                failures.Add($"{path}:LegalEntity must refer to a code in Licensing:LegalEntities.");

            if (string.IsNullOrWhiteSpace(rule.ClassOfBusiness))
                failures.Add($"{path}:ClassOfBusiness is required.");
            if (rule.OwnSharePercent is null or <= 0m or > 100m)
                failures.Add($"{path}:OwnSharePercent must be greater than 0 and at most 100.");
            if (rule.MaximumLine is null or <= 0m)
                failures.Add($"{path}:MaximumLine must be greater than 0.");

            if (!string.IsNullOrWhiteSpace(rule.LegalEntity) && !string.IsNullOrWhiteSpace(rule.ClassOfBusiness)
                && !combinations.Add(MaximumLineSizeOptions.NormalizeKey(rule.LegalEntity, rule.ClassOfBusiness)))
            {
                failures.Add($"{path} duplicates the combination '{rule.LegalEntity.Trim()}' / '{rule.ClassOfBusiness.Trim()}'.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
