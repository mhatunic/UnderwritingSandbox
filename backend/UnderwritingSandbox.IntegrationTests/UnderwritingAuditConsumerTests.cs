using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Events;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class UnderwritingAuditConsumerTests(BindApiFixture fixture) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task FailedInsertKeepsOffsetPendingAndRedeliveryDoesNotDuplicateAudit()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var cancellationToken = deadline.Token;
        var topic = new TopicPartition(BindApiFixture.EventsTopic, new Partition(0));
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = fixture.KafkaBootstrapServers }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification
        {
            Name = topic.Topic, NumPartitions = 1, ReplicationFactor = 1
        }], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });

        using var producer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers, Acks = Acks.All, MessageTimeoutMs = 5_000
        }).Build();
        using var offsets = new ConsumerBuilder<Ignore, Ignore>(new ConsumerConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers,
            GroupId = "underwriting-audit",
            EnableAutoCommit = false
        }).Build();
        using var client = fixture.CreateClient();
        await using var context = fixture.CreateContext();

        var first = CreateEvent("system:submission-api", UnderwritingEventTypes.SubmissionCreated,
            new SubmissionCreatedV1(5, "Cyber"));
        var firstOffset = await PublishAsync(first);
        await WaitForOffsetAsync(firstOffset + 1);
        Assert.True(await context.AuditEntries.AnyAsync(row => row.EventId == first.EventId, cancellationToken));

        await context.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "AuditEntries" ADD CONSTRAINT "TestBlockAuditInsert"
            CHECK ("EventType" <> 'ControlsEvaluated') NOT VALID
            """, cancellationToken);

        var blocked = CreateEvent("demo:underwriter:LEJLA", UnderwritingEventTypes.ControlsEvaluated,
            new ControlsEvaluatedV1("Quote", null, null, null, "Failed",
                [new ControlOutcomeV1("CUSTOMER_VALIDATION", "Failed", "Klijent čeka provjeru.", null)]));
        var later = CreateEvent("demo:underwriter:LEJLA", UnderwritingEventTypes.QuoteIssued,
            new QuoteIssuedV1(41, 73));
        var blockedOffset = await PublishAsync(blocked);
        await PublishAsync(later);

        await fixture.WaitForAuditInsertFailureAsync(cancellationToken);
        Assert.Equal(blockedOffset, GetCommittedOffset());
        Assert.False(await context.AuditEntries.AnyAsync(row => row.EventId == blocked.EventId || row.EventId == later.EventId,
            cancellationToken));

        await context.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "AuditEntries" DROP CONSTRAINT "TestBlockAuditInsert"
            """, cancellationToken);

        var duplicateOffset = await PublishAsync(blocked);
        await WaitForOffsetAsync(duplicateOffset + 1);
        var rows = await context.AuditEntries.AsNoTracking().OrderBy(row => row.Id).ToListAsync(cancellationToken);
        Assert.Equal(new[] { first.EventId, blocked.EventId, later.EventId }, rows.Select(row => row.EventId));
        Assert.Equal("Failed", rows[1].Payload.GetProperty("checks")[0].GetProperty("status").GetString());

        async Task<long> PublishAsync<T>(UnderwritingEvent<T> @event)
        {
            var result = await producer.ProduceAsync(topic, new Message<string, string>
            {
                Key = @event.PartitionKey,
                Value = JsonSerializer.Serialize(@event, JsonSerializerOptions.Web)
            }, cancellationToken);
            return result.Offset.Value;
        }

        long GetCommittedOffset() => offsets.Committed([topic], TimeSpan.FromSeconds(5)).Single().Offset.Value;

        async Task WaitForOffsetAsync(long expectedOffset)
        {
            while (GetCommittedOffset() != expectedOffset)
                await Task.Delay(TimeSpan.FromMilliseconds(200), cancellationToken);
        }
    }

    private static UnderwritingEvent<T> CreateEvent<T>(string actorId, string eventType, T payload) =>
        new(Guid.NewGuid(), eventType, 17, DateTimeOffset.UtcNow, actorId, payload);
}
