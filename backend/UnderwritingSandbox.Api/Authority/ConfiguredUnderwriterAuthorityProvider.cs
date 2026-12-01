using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Quotes;

namespace UnderwritingSandbox.Api.Authority;

internal sealed class ConfiguredUnderwriterAuthorityProvider(IOptions<UnderwritingAuthorityOptions> options)
    : IUnderwriterAuthorityProvider
{
    public UnderwriterAuthority? GetUnderwriter() => Find(options.Value.DemoUnderwriterId);
    public UnderwriterAuthority? GetApprover() => Find(options.Value.DemoApproverId);

    private UnderwriterAuthority? Find(string? id)
    {
        var person = options.Value.Underwriters.FirstOrDefault(candidate =>
            string.Equals(candidate.Id?.Trim(), id?.Trim(), StringComparison.OrdinalIgnoreCase));
        return person is { Id: { } personId, Limit: { } limit }
            ? new(personId.Trim().ToUpperInvariant(), limit, person.CanApprove)
            : null;
    }
}
