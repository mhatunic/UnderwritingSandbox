namespace UnderwritingSandbox.Application.Quotes;

public sealed record UnderwriterAuthority(string Id, decimal Limit, bool CanApprove);

public interface IUnderwriterAuthorityProvider
{
    UnderwriterAuthority? GetUnderwriter();
    UnderwriterAuthority? GetApprover();
}
