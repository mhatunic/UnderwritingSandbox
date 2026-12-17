using MongoDB.Driver;
using UnderwritingSandbox.Application.Portfolio;

namespace UnderwritingSandbox.Infrastructure.Portfolio;

public sealed class MongoPortfolioReadModel(IMongoDatabase database)
{
    public const string CollectionName = "bound_policies";

    private readonly IMongoCollection<BoundPolicyReadDocument> _policies =
        database.GetCollection<BoundPolicyReadDocument>(CollectionName);

    public Task UpsertAsync(BoundPolicyReadDocument policy, CancellationToken cancellationToken) =>
        _policies.ReplaceOneAsync(existing => existing.PolicyId == policy.PolicyId, policy,
            new ReplaceOptions { IsUpsert = true }, cancellationToken);

    public async Task<IReadOnlyList<PortfolioLimitTotal>> ListTotalsAsync(CancellationToken cancellationToken) =>
        await _policies.Aggregate()
            .Group(
                policy => new { policy.Region, policy.ClassOfBusiness },
                group => new PortfolioLimitTotal(
                    group.Key.Region, group.Key.ClassOfBusiness, group.Sum(policy => policy.BoundLimit)))
            .SortBy(total => total.Region)
            .ThenBy(total => total.ClassOfBusiness)
            .ToListAsync(cancellationToken);
}
