using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Infrastructure.Messaging;
using Xunit.Abstractions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindTraceTests(BindApiFixture fixture, ITestOutputHelper output) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task PreservesTraceContextFromHttpThroughOutboxAndRabbitMqRetry()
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
        var retryCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Microsoft.AspNetCore" or BindTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = span =>
            {
                if (span.TraceId != traceId)
                    return;

                spans.Enqueue(span);
                if (span.Kind == ActivityKind.Consumer && span.GetTagItem("underwriting.bind.retry_count") is 1)
                    retryCompleted.TrySetResult();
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

        await retryCompleted.Task.WaitAsync(token);
        var server = Assert.Single(spans, span => span.Kind == ActivityKind.Server);
        var published = Assert.Single(spans, span => span.Kind == ActivityKind.Producer);
        var deliveries = spans.Where(span => span.Kind == ActivityKind.Consumer).ToArray();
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
        Assert.All(spans, span => Assert.Equal(traceState, span.TraceStateString));
        Assert.Equal(4, spans.Select(span => span.SpanId).Distinct().Count());

        var outbox = await database.OutboxMessages.SingleAsync(row => row.BindRequestId == accepted.RequestId, token);
        Assert.Equal(server.Id, outbox.TraceParent);
        Assert.Equal(traceState, outbox.TraceState);
        Assert.All(deliveries, span => Assert.Equal(outbox.MessageId, span.GetTagItem("messaging.message.id")));
        var bind = await database.BindRequests.SingleAsync(row => row.Id == accepted.RequestId, token);
        Assert.Equal(BindRequestStatus.Bound, bind.Status);
        Assert.Single(await database.Policies.Where(row => row.BindRequestId == bind.Id).ToListAsync(token));
        Assert.Single(await database.InboxMessages.Where(row => row.BindRequestId == bind.Id).ToListAsync(token));

        foreach (var span in spans)
            output.WriteLine($"TraceId={span.TraceId} SpanId={span.SpanId} Parent={span.ParentSpanId} " +
                $"Operation={span.DisplayName} Retry={span.GetTagItem("underwriting.bind.retry_count")} Status={span.Status}");
    }

    private sealed record AcceptedBind(int RequestId);
}
