using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class CheckBrokerHandler(IBrokerRepository brokers)
{
    public async Task<ControlResult> HandleAsync(int brokerId, string region, ControlStage stage)
    {
        var broker = await brokers.FindAsync(brokerId);
        if (broker is null)
            return BrokerApprovalControl.Evaluate(false, null, region, stage);

        if (string.IsNullOrWhiteSpace(region))
            return BrokerApprovalControl.Evaluate(true, null, region, stage);

        var approval = await brokers.GetApprovalAsync(brokerId, region);
        return BrokerApprovalControl.Evaluate(true, approval, region, stage);
    }
}
