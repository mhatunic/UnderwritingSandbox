namespace UnderwritingSandbox.Domain.Brokers;

public sealed class Broker
{
    public int Id { get; private set; }
    public string Name { get; private set; }

    public Broker(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }
}
