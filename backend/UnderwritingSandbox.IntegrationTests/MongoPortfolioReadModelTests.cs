using DotNet.Testcontainers.Builders;
using MongoDB.Bson;
using MongoDB.Driver;
using UnderwritingSandbox.Infrastructure.Portfolio;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class MongoPortfolioReadModelTests
{
    [Fact]
    public async Task UpsertKeepsOneDocumentPerPolicyAndPreservesTheExactBoundLimit()
    {
        const int mongoPort = 27017;
        await using var mongo = new ContainerBuilder("mongo:8.0")
            .WithPortBinding(mongoPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(mongoPort))
            .Build();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        await mongo.StartAsync(token);

        var client = new MongoClient($"mongodb://{mongo.Hostname}:{mongo.GetMappedPublicPort(mongoPort)}");
        var database = client.GetDatabase("portfolio_integration");
        var readModel = new MongoPortfolioReadModel(database);
        var policy = new BoundPolicyReadDocument(42, 12, 7, "EUROPE", "Cyber", 100_000.25m);
        var anotherPolicy = policy with { PolicyId = 43, QuoteOptionId = 8 };

        // Concurrent delivery and a later redelivery all refer to the same policy.
        await Task.WhenAll(readModel.UpsertAsync(policy, token), readModel.UpsertAsync(policy, token));
        await readModel.UpsertAsync(policy, token);
        await readModel.UpsertAsync(anotherPolicy, token);

        var collection = database.GetCollection<BsonDocument>(MongoPortfolioReadModel.CollectionName);
        var documents = await collection.Find(FilterDefinition<BsonDocument>.Empty)
            .Sort(Builders<BsonDocument>.Sort.Ascending("_id"))
            .ToListAsync(token);

        Assert.Collection(documents,
            document => AssertPolicy(document, policy),
            document => AssertPolicy(document, anotherPolicy));
    }

    private static void AssertPolicy(BsonDocument document, BoundPolicyReadDocument policy)
    {
        Assert.Equal(policy.PolicyId, document["_id"].AsInt32);
        Assert.Equal(policy.SubmissionId, document["submissionId"].AsInt32);
        Assert.Equal(policy.QuoteOptionId, document["quoteOptionId"].AsInt32);
        Assert.Equal(policy.Region, document["region"].AsString);
        Assert.Equal(policy.ClassOfBusiness, document["classOfBusiness"].AsString);
        Assert.Equal(BsonType.Decimal128, document["boundLimit"].BsonType);
        Assert.Equal(policy.BoundLimit, Decimal128.ToDecimal(document["boundLimit"].AsDecimal128));
    }
}
