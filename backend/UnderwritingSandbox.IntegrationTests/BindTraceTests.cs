using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Portfolio;
using Xunit.Abstractions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindTraceTests(BindApiFixture fixture, ITestOutputHelper output) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task PreservesTraceContextThroughRabbitMqRetryAndPolicyBoundKafkaConsumers()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = deadline.Token;
        using var admin = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers
        }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification
        {
            Name = BindApiFixture.EventsTopic, NumPartitions = 1, ReplicationFactor = 1
        }], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });

        using var client = fixture.CreateClient();
        var (submissionId, _, quoteId, _, optionId) = await BindFlowTests.CreateEligibleQuoteAsync(client);

        await using var database = fixture.CreateContext();
        // A PostgreSQL sequence advances even if the first Bind transaction rolls back.
        await database.Database.ExecuteSqlRawAsync("""
            CREATE SEQUENCE bind_test_attempt;
            CREATE FUNCTION fail_first_bind_inbox_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF nextval('bind_test_attempt') = 1 THEN
                    RAISE EXCEPTION 'Simulated transient Bind failure';
                END IF;
                RETURN NEW;
            END;
            $$;
            CREATE TRIGGER fail_first_bind_inbox_insert BEFORE INSERT ON "InboxMessages"
                FOR EACH ROW EXECUTE FUNCTION fail_first_bind_inbox_insert();
            """, token);

        var traceId = ActivityTraceId.CreateRandom();
        var clientSpanId = ActivitySpanId.CreateRandom();
        const string traceState = "sandbox=retry-test";
        var spans = new ConcurrentQueue<Activity>();
        var retryCompleted = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
        var auditCompleted = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
        var portfolioCompleted = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is
                "Microsoft.AspNetCore" or BindTelemetry.SourceName or UnderwritingKafkaTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = span =>
            {
                if (span.TraceId != traceId)
                    return;

                spans.Enqueue(span);
                if (span.Kind == ActivityKind.Consumer && span.GetTagItem("underwriting.bind.retry_count") is 1)
                    retryCompleted.TrySetResult(span);

                if (span.Kind == ActivityKind.Consumer &&
                    span.GetTagItem("underwriting.event.type") is UnderwritingEventTypes.PolicyBound &&
                    span.Status != ActivityStatusCode.Error)
                {
                    switch (span.GetTagItem("messaging.consumer.group.name"))
                    {
                        case "underwriting-audit":
                            auditCompleted.TrySetResult(span);
                            break;
                        case "underwriting-portfolio":
                            portfolioCompleted.TrySetResult(span);
                            break;
                    }
                }
            }
        };
        ActivitySource.AddActivityListener(listener);

        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"/submissions/{submissionId}/quotes/{quoteId}/options/{optionId}/bind");
        request.Headers.Add("traceparent", $"00-{traceId}-{clientSpanId}-01");
        request.Headers.Add("tracestate", traceState);
        using var response = await client.SendAsync(request, token);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var accepted = Assert.IsType<AcceptedBind>(await response.Content.ReadFromJsonAsync<AcceptedBind>(token));

        var successfulDelivery = await retryCompleted.Task.WaitAsync(token);
        var server = Assert.Single(spans, span => span.Kind == ActivityKind.Server);
        var published = Assert.Single(spans, span => span.Source.Name == BindTelemetry.SourceName &&
            span.Kind == ActivityKind.Producer);
        var deliveries = spans.Where(span => span.Source.Name == BindTelemetry.SourceName &&
            span.Kind == ActivityKind.Consumer).ToArray();
        Assert.Equal(clientSpanId, server.ParentSpanId);
        Assert.Equal(server.SpanId, published.ParentSpanId);
        Assert.Collection(deliveries,
            first =>
            {
                Assert.Equal(0, first.GetTagItem("underwriting.bind.retry_count"));
                Assert.Equal(ActivityStatusCode.Error, first.Status);
            },
            retry =>
            {
                Assert.Equal(1, retry.GetTagItem("underwriting.bind.retry_count"));
                Assert.NotEqual(ActivityStatusCode.Error, retry.Status);
            });
        Assert.All(deliveries, span => Assert.Equal(published.SpanId, span.ParentSpanId));
        Assert.Equal(4, deliveries.Append(server).Append(published).Select(span => span.SpanId).Distinct().Count());

        var outbox = await database.OutboxMessages.SingleAsync(row => row.BindRequestId == accepted.RequestId, token);
        Assert.Equal(server.Id, outbox.TraceParent);
        Assert.Equal(traceState, outbox.TraceState);
        Assert.All(deliveries, span => Assert.Equal(outbox.MessageId, span.GetTagItem("messaging.message.id")));
        var bind = await database.BindRequests.SingleAsync(row => row.Id == accepted.RequestId, token);
        Assert.Equal(BindRequestStatus.Bound, bind.Status);
        var policy = Assert.Single(await database.Policies.Where(row => row.BindRequestId == bind.Id).ToListAsync(token));
        Assert.Single(await database.InboxMessages.Where(row => row.BindRequestId == bind.Id).ToListAsync(token));

        var auditSpan = await auditCompleted.Task.WaitAsync(token);
        var portfolioSpan = await portfolioCompleted.Task.WaitAsync(token);
        var auditEntry = await database.AuditEntries.SingleAsync(row => row.SubmissionId == submissionId &&
            row.EventType == UnderwritingEventTypes.PolicyBound, token);
        // Consumer commits can finish before the dispatcher records its Kafka confirmation.
        while (!await database.UnderwritingOutboxMessages.AnyAsync(
                   row => row.EventId == auditEntry.EventId && row.PublishedAt != null, token))
            await Task.Delay(50, token);
        var kafkaOutbox = await database.UnderwritingOutboxMessages.SingleAsync(row => row.EventId == auditEntry.EventId, token);
        Assert.Equal(successfulDelivery.Id, kafkaOutbox.TraceParent);
        Assert.Equal(traceState, kafkaOutbox.TraceState);

        var eventId = auditEntry.EventId.ToString();
        var kafkaPublish = Assert.Single(spans, span => span.Source.Name == UnderwritingKafkaTelemetry.SourceName &&
            span.Kind == ActivityKind.Producer && Equals(span.GetTagItem("messaging.message.id"), eventId));
        Assert.Equal(successfulDelivery.SpanId, kafkaPublish.ParentSpanId);
        Assert.All(new[] { auditSpan, portfolioSpan }, span =>
        {
            Assert.Equal(traceId, span.TraceId);
            Assert.Equal(kafkaPublish.SpanId, span.ParentSpanId);
            Assert.Equal(eventId, span.GetTagItem("messaging.message.id"));
        });
        Assert.NotEqual(auditSpan.SpanId, portfolioSpan.SpanId);
        Assert.All(new[] { server, published, successfulDelivery, kafkaPublish, auditSpan, portfolioSpan },
            span => Assert.Equal(traceState, span.TraceStateString));

        var documents = fixture.GetMongoDatabase()
            .GetCollection<BoundPolicyReadDocument>(MongoPortfolioReadModel.CollectionName);
        var document = Assert.Single(await documents.Find(row => row.PolicyId == policy.Id).ToListAsync(token));
        Assert.Equal(submissionId, document.SubmissionId);
        Assert.Equal(optionId, document.QuoteOptionId);
        Assert.Equal(120_000m, document.BoundLimit);

        foreach (var span in new[] { server, published, deliveries[0], successfulDelivery, kafkaPublish, auditSpan, portfolioSpan })
            output.WriteLine($"TraceId={span.TraceId} SpanId={span.SpanId} Parent={span.ParentSpanId} " +
                $"Operation={span.DisplayName} Retry={span.GetTagItem("underwriting.bind.retry_count")} " +
                $"Group={span.GetTagItem("messaging.consumer.group.name")} Status={span.Status}");
    }

    private sealed record AcceptedBind(int RequestId);
}
