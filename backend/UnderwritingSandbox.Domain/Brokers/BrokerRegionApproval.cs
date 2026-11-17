namespace UnderwritingSandbox.Domain.Brokers;

public sealed class BrokerRegionApproval
{
    public int BrokerId { get; private set; }
    public Broker Broker { get; private set; } = null!;
    public string Region { get; private set; } = "";
    public bool IsApproved { get; private set; }

    private BrokerRegionApproval() { }

    public BrokerRegionApproval(int brokerId, string region, bool isApproved)
    {
        if (brokerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(brokerId));

        ArgumentException.ThrowIfNullOrWhiteSpace(region);

        BrokerId = brokerId;
        Region = region.Trim().ToUpperInvariant();
        IsApproved = isApproved;
    }
}
