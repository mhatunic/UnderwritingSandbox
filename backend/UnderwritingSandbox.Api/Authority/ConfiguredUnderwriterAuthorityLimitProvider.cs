using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Controls;

namespace UnderwritingSandbox.Api.Authority;

internal sealed class ConfiguredUnderwriterAuthorityLimitProvider(IOptions<UnderwritingAuthorityOptions> options)
    : IUnderwriterAuthorityLimitProvider
{
    public decimal? GetLimit()
    {
        var config = options.Value;
        var underwriter = config.Underwriters.FirstOrDefault(candidate =>
            string.Equals(candidate.Id?.Trim(), config.DemoUnderwriterId?.Trim(), StringComparison.OrdinalIgnoreCase));

        return underwriter?.Limit;
    }
}
