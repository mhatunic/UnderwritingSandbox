using UnderwritingSandbox.Application.Controls;

namespace UnderwritingSandbox.Infrastructure.MaximumLineSize;

public sealed class ConfiguredMaximumLineSizeLookup(MaximumLineSizeOptions options) : IMaximumLineSizeLookup
{
    private readonly IReadOnlyDictionary<(string LegalEntity, string ClassOfBusiness), MaximumLineSizeLimits> _limits =
        options.Rules.ToDictionary(
            rule => MaximumLineSizeOptions.NormalizeKey(rule!.LegalEntity!, rule.ClassOfBusiness!),
            rule => new MaximumLineSizeLimits(rule!.OwnSharePercent!.Value, rule.MaximumLine!.Value));

    public MaximumLineSizeLimits? Find(string? legalEntity, string? classOfBusiness)
    {
        if (string.IsNullOrWhiteSpace(legalEntity) || string.IsNullOrWhiteSpace(classOfBusiness))
            return null;

        return _limits.GetValueOrDefault(MaximumLineSizeOptions.NormalizeKey(legalEntity, classOfBusiness));
    }
}
