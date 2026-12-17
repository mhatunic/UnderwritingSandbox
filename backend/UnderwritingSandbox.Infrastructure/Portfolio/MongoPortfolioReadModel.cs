using MongoDB.Driver;

namespace UnderwritingSandbox.Infrastructure.Portfolio;

public sealed class MongoPortfolioReadModel(IMongoDatabase database)
{
    public const string CollectionName = "bound_policies";

    private readonly IMongoCollection<BoundPolicyReadDocument> _policies =
        database.GetCollection<BoundPolicyReadDocument>(CollectionName);

    public Task UpsertAsync(BoundPolicyReadDocument policy, CancellationToken cancellationToken) =>
        _policies.ReplaceOneAsync(existing => existing.PolicyId == policy.PolicyId, policy,
            new ReplaceOptions { IsUpsert = true }, cancellationToken);
}
