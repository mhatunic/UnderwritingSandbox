namespace UnderwritingSandbox.Domain.Insureds;

public sealed class Insured
{
    public int Id { get; private set; }
    public string Name { get; private set; }

    public Insured(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }
}
