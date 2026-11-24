namespace UnderwritingSandbox.Domain.Insureds;

public sealed class Insured
{
    public int Id { get; private set; }
    public string Name { get; private set; }
    // Null is reserved for records created before verification status was introduced.
    public InsuredVerificationStatus? VerificationStatus { get; private set; } =
        InsuredVerificationStatus.Pending;

    public Insured(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }
}
