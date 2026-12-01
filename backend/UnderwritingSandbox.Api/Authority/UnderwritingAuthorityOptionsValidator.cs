using Microsoft.Extensions.Options;

namespace UnderwritingSandbox.Api.Authority;

internal sealed class UnderwritingAuthorityOptionsValidator : IValidateOptions<UnderwritingAuthorityOptions>
{
    public ValidateOptionsResult Validate(string? name, UnderwritingAuthorityOptions options)
    {
        var section = UnderwritingAuthorityOptions.SectionName;
        if (options.Underwriters is not { Count: > 0 })
            return ValidateOptionsResult.Fail($"{section}:Underwriters must contain at least one underwriter.");

        var failures = new List<string>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < options.Underwriters.Count; index++)
        {
            var underwriter = options.Underwriters[index];
            var path = $"{section}:Underwriters:{index}";
            if (string.IsNullOrWhiteSpace(underwriter?.Id))
                failures.Add($"{path}:Id is required.");
            else if (!ids.Add(underwriter.Id.Trim()))
                failures.Add($"{path}:Id duplicates an existing underwriter.");

            if (string.IsNullOrWhiteSpace(underwriter?.Name))
                failures.Add($"{path}:Name is required.");

            if (underwriter?.Limit is not decimal limit || limit < 0m || decimal.Round(limit, 2) != limit)
                failures.Add($"{path}:Limit must be zero or greater with at most two decimal places.");
        }

        if (string.IsNullOrWhiteSpace(options.DemoUnderwriterId) || !ids.Contains(options.DemoUnderwriterId.Trim()))
            failures.Add($"{section}:DemoUnderwriterId must refer to a configured underwriter.");

        if (string.IsNullOrWhiteSpace(options.DemoApproverId) || !ids.Contains(options.DemoApproverId.Trim()))
            failures.Add($"{section}:DemoApproverId must refer to a configured underwriter.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
