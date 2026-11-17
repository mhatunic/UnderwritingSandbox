using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Domain.Brokers;

namespace UnderwritingSandbox.Infrastructure.Persistence;

public static class BrokerSeedData
{
    public static async Task SeedAsync(UnderwritingDbContext context)
    {
        var examples = new[]
        {
            (Name: "Adria Brokers", IsApproved: true),
            (Name: "Una Brokers", IsApproved: false),
            (Name: "Neretva Brokers", IsApproved: false)
        };

        foreach (var example in examples)
        {
            var broker = await context.Brokers
                .OrderBy(b => b.Id)
                .FirstOrDefaultAsync(b => b.Name == example.Name);

            if (broker is null)
            {
                broker = new Broker(example.Name);
                context.Brokers.Add(broker);
                await context.SaveChangesAsync();
            }

            var approvalExists = await context.BrokerRegionApprovals
                .AnyAsync(a => a.BrokerId == broker.Id && a.Region == "EUROPE");

            if (!approvalExists)
            {
                context.BrokerRegionApprovals.Add(
                    new BrokerRegionApproval(broker.Id, "EUROPE", example.IsApproved));
            }
        }

        await context.SaveChangesAsync();
    }
}
