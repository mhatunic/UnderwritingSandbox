using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using MongoDB.Driver;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Application.Portfolio;
using UnderwritingSandbox.Infrastructure.Portfolio;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PortfolioReplayTests(BindApiFixture fixture) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task ResettingPortfolioOffsetsRecreatesTheSamePoliciesAndDashboardTotals()
    {
        const string portfolioGroup = "underwriting-portfolio";
        const string backupCollection = "bound_policies_before_replay";
        const string topic = BindApiFixture.EventsTopic;
        var partitions = new[] { new TopicPartition(topic, 0), new TopicPartition(topic, 1) };
        var bootstrap = fixture.KafkaBootstrapServers;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        var token = deadline.Token;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrap }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = 2, ReplicationFactor = 1 }],
            new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });
        using var producer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = bootstrap, Acks = Acks.All, MessageTimeoutMs = 5_000
        }).Build();
        using var portfolioOffsets = CreateOffsetReader(portfolioGroup);
        using var auditOffsets = CreateOffsetReader("underwriting-audit");
        using var http = fixture.CreateClient();
        var hostDatabase = fixture.GetMongoDatabase();
        using var mongo = new MongoClient(hostDatabase.Client.Settings);
        var database = mongo.GetDatabase(hostDatabase.DatabaseNamespace.DatabaseName);
        var portfolio = new MongoPortfolioReadModel(database);

        var first = CreateEvent(new PolicyBoundV1(21, 31, 41, 51, "EUROPE", "Cyber", 100_000.25m), 12);
        await PublishAsync(partitions[0], first);
        await PublishAsync(partitions[1],
            CreateEvent(new PolicyBoundV1(22, 32, 42, 52, "EUROPE", "Cyber", 50_000.75m), 13));
        await PublishAsync(partitions[1],
            CreateEvent(new PolicyBoundV1(23, 33, 43, 53, "NORTH_AMERICA", "Property", 200_000m), 14));
        await PublishAsync(partitions[0], first);
        var watermarks = partitions.Select(partition =>
            portfolioOffsets.QueryWatermarkOffsets(partition, TimeSpan.FromSeconds(5))).ToArray();
        var ends = watermarks.Select(watermark => watermark.High).ToArray();
        var starts = watermarks.Select(watermark => watermark.Low).ToArray();
        Assert.Equal(new long[] { 2, 2 }, ends.Select(offset => offset.Value));

        await WaitForOffsetsAsync(portfolioOffsets, ends);
        await WaitForOffsetsAsync(auditOffsets, ends);
        var beforePolicies = await ReadPoliciesAsync(MongoPortfolioReadModel.CollectionName);
        var beforeTotals = await portfolio.ListTotalsAsync(token);
        Assert.Equal(new[] { 21, 22, 23 }, beforePolicies.Select(policy => policy.PolicyId));
        Assert.Equal(new[]
        {
            new PortfolioLimitTotal("EUROPE", "Cyber", 150_001m),
            new PortfolioLimitTotal("NORTH_AMERICA", "Property", 200_000m)
        }, beforeTotals);

        await fixture.StopApiAsync();
        await database.RenameCollectionAsync(MongoPortfolioReadModel.CollectionName, backupCollection,
            cancellationToken: token);
        Assert.Empty(await portfolio.ListTotalsAsync(token));

        var earliest = partitions.Zip(starts,
            (partition, offset) => new TopicPartitionOffset(partition, offset)).ToList();
        await admin.AlterConsumerGroupOffsetsAsync([new ConsumerGroupTopicPartitionOffsets(portfolioGroup, earliest)],
            new AlterConsumerGroupOffsetsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });
        Assert.Equal(starts, ReadOffsets(portfolioOffsets));
        Assert.Equal(ends, ReadOffsets(auditOffsets));

        using var replayApi = fixture.CreateClient();
        await WaitForOffsetsAsync(portfolioOffsets, ends);

        Assert.Equal(beforePolicies, await ReadPoliciesAsync(MongoPortfolioReadModel.CollectionName));
        Assert.Equal(beforePolicies, await ReadPoliciesAsync(backupCollection));
        Assert.Equal(beforeTotals, await portfolio.ListTotalsAsync(token));
        Assert.Equal(ends, ReadOffsets(auditOffsets));

        IConsumer<Ignore, Ignore> CreateOffsetReader(string group) =>
            new ConsumerBuilder<Ignore, Ignore>(new ConsumerConfig
            {
                BootstrapServers = bootstrap, GroupId = group, EnableAutoCommit = false
            }).Build();

        Offset[] ReadOffsets(IConsumer<Ignore, Ignore> consumer) =>
            consumer.Committed(partitions, TimeSpan.FromSeconds(5))
                .OrderBy(result => result.Partition.Value).Select(result => result.Offset).ToArray();

        async Task WaitForOffsetsAsync(IConsumer<Ignore, Ignore> consumer, Offset[] expected)
        {
            while (!ReadOffsets(consumer).SequenceEqual(expected))
                await Task.Delay(TimeSpan.FromMilliseconds(200), token);
        }

        Task<List<BoundPolicyReadDocument>> ReadPoliciesAsync(string collectionName) =>
            database.GetCollection<BoundPolicyReadDocument>(collectionName)
                .Find(FilterDefinition<BoundPolicyReadDocument>.Empty).SortBy(policy => policy.PolicyId)
                .ToListAsync(token);

        Task PublishAsync(TopicPartition partition, UnderwritingEvent<PolicyBoundV1> @event) =>
            producer.ProduceAsync(partition, new Message<string, string>
            {
                Key = @event.PartitionKey,
                Value = JsonSerializer.Serialize(@event, JsonSerializerOptions.Web)
            }, token);
    }

    private static UnderwritingEvent<PolicyBoundV1> CreateEvent(PolicyBoundV1 policy, int submissionId) =>
        new(Guid.NewGuid(), UnderwritingEventTypes.PolicyBound, submissionId, DateTimeOffset.UtcNow,
            "system:portfolio-replay-test", policy);
}
