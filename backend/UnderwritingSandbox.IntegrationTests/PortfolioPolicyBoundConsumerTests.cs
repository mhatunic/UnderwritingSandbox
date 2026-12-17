using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using MongoDB.Bson;
using MongoDB.Driver;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Infrastructure.Portfolio;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PortfolioPolicyBoundConsumerTests(BindApiFixture fixture) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task MongoFailureKeepsOffsetPendingAndRedeliveryDoesNotDuplicateThePolicy()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        var topic = new TopicPartition(BindApiFixture.EventsTopic, new Partition(0));
        var bootstrap = fixture.KafkaBootstrapServers;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrap }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification
        {
            Name = topic.Topic, NumPartitions = 1, ReplicationFactor = 1
        }], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });
        using var producer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = bootstrap, Acks = Acks.All, MessageTimeoutMs = 5_000
        }).Build();
        using var portfolioOffsets = CreateOffsetReader("underwriting-portfolio");
        using var auditOffsets = CreateOffsetReader("underwriting-audit");
        using var client = fixture.CreateClient();

        var database = fixture.GetMongoDatabase();
        var collectionName = MongoPortfolioReadModel.CollectionName;
        await database.CreateCollectionAsync(collectionName, new CreateCollectionOptions<BsonDocument>
        {
            Validator = new BsonDocument("_id", new BsonDocument("$ne", 42))
        }, token);
        var policies = database.GetCollection<BoundPolicyReadDocument>(collectionName);

        var first = await PublishAsync(CreateEvent(UnderwritingEventTypes.QuoteIssued, new QuoteIssuedV1(8, 21)));
        await WaitForOffsetAsync(portfolioOffsets, first + 1);
        Assert.Empty(await policies.Find(FilterDefinition<BoundPolicyReadDocument>.Empty).ToListAsync(token));

        var blocked = CreateEvent(UnderwritingEventTypes.PolicyBound,
            new PolicyBoundV1(42, 61, 8, 21, "EUROPE", "Cyber", 100_000.25m));
        var later = CreateEvent(UnderwritingEventTypes.PolicyBound,
            new PolicyBoundV1(43, 62, 8, 22, "EUROPE", "Cyber", 120_000m));
        var blockedOffset = await PublishAsync(blocked);
        var laterOffset = await PublishAsync(later);

        await fixture.WaitForPortfolioWriteFailureAsync(token);
        await WaitForOffsetAsync(auditOffsets, laterOffset + 1);
        Assert.Equal(blockedOffset, GetCommittedOffset(portfolioOffsets));
        Assert.Empty(await policies.Find(FilterDefinition<BoundPolicyReadDocument>.Empty).ToListAsync(token));

        await database.RunCommandAsync<BsonDocument>(new BsonDocument
        {
            { "collMod", collectionName },
            { "validator", new BsonDocument() }
        }, cancellationToken: token);

        var duplicateOffset = await PublishAsync(blocked);
        await WaitForOffsetAsync(portfolioOffsets, duplicateOffset + 1);
        var documents = await policies.Find(FilterDefinition<BoundPolicyReadDocument>.Empty)
            .SortBy(policy => policy.PolicyId).ToListAsync(token);
        Assert.Equal(new[]
        {
            new BoundPolicyReadDocument(42, 17, 21, "EUROPE", "Cyber", 100_000.25m),
            new BoundPolicyReadDocument(43, 17, 22, "EUROPE", "Cyber", 120_000m)
        }, documents);

        IConsumer<Ignore, Ignore> CreateOffsetReader(string groupId) =>
            new ConsumerBuilder<Ignore, Ignore>(new ConsumerConfig
            {
                BootstrapServers = bootstrap, GroupId = groupId, EnableAutoCommit = false
            }).Build();

        async Task<long> PublishAsync<T>(UnderwritingEvent<T> @event)
        {
            var result = await producer.ProduceAsync(topic, new Message<string, string>
            {
                Key = @event.PartitionKey,
                Value = JsonSerializer.Serialize(@event, JsonSerializerOptions.Web)
            }, token);
            return result.Offset.Value;
        }

        long GetCommittedOffset(IConsumer<Ignore, Ignore> consumer) =>
            consumer.Committed([topic], TimeSpan.FromSeconds(5)).Single().Offset.Value;

        async Task WaitForOffsetAsync(IConsumer<Ignore, Ignore> consumer, long expectedOffset)
        {
            while (GetCommittedOffset(consumer) < expectedOffset)
                await Task.Delay(TimeSpan.FromMilliseconds(200), token);
        }
    }

    private static UnderwritingEvent<T> CreateEvent<T>(string type, T payload) =>
        new(Guid.NewGuid(), type, 17, DateTimeOffset.UtcNow, "system:portfolio-test", payload);
}
