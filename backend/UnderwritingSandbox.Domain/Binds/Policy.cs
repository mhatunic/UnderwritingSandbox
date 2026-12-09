namespace UnderwritingSandbox.Domain.Binds;

public sealed class Policy
{
    public int Id { get; private set; }
    public int BindRequestId { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }

    private Policy() { }

    public Policy(int bindRequestId, DateTimeOffset issuedAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bindRequestId);

        BindRequestId = bindRequestId;
        IssuedAt = issuedAt.ToUniversalTime();
    }
}
