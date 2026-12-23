using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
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

public sealed class RejectedBindTraceTests(BindApiFixture fixture, ITestOutputHelper output) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task RejectedBindTracesControlsToBothConsumersWithoutProjectingAPolicy()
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
        var path = $"/submissions/{submissionId}";
        var submission = Assert.IsType<SubmissionVersion>(await client.GetFromJsonAsync<SubmissionVersion>(path, token));
        // An otherwise eligible quote becomes blocked when the real Bind controls re-evaluate the risk location.
        using var changed = await client.PutAsJsonAsync(path + "/risk-locations", new
        {
            submission.Version,
            riskLocations = new[] { new { name = "Berlin", countryCode = "DE" } }
        }, token);
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);

        var traceId = ActivityTraceId.CreateRandom();
        var ended = Channel.CreateUnbounded<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is
                "Microsoft.AspNetCore" or BindTelemetry.SourceName or UnderwritingKafkaTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = span =>
            {
                if (span.TraceId == traceId)
                    ended.Writer.TryWrite(span);
            }
        };
        ActivitySource.AddActivityListener(listener);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{path}/quotes/{quoteId}/options/{optionId}/bind");
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        using var response = await client.SendAsync(request, token);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var accepted = Assert.IsType<BindStatus>(await response.Content.ReadFromJsonAsync<BindStatus>(token));

        var spans = new List<Activity>();
        for (var index = 0; index < 6; index++)
            spans.Add(await ended.Reader.ReadAsync(token));

        var server = Assert.Single(spans, span => span.Kind == ActivityKind.Server);
        var rabbitPublish = Assert.Single(spans, span =>
            span.Source.Name == BindTelemetry.SourceName && span.Kind == ActivityKind.Producer);
        var worker = Assert.Single(spans, span =>
            span.Source.Name == BindTelemetry.SourceName && span.Kind == ActivityKind.Consumer);
        var kafkaPublish = Assert.Single(spans, span =>
            span.Source.Name == UnderwritingKafkaTelemetry.SourceName && span.Kind == ActivityKind.Producer);
        var consumers = spans.Where(span =>
            span.Source.Name == UnderwritingKafkaTelemetry.SourceName && span.Kind == ActivityKind.Consumer).ToArray();

        Assert.Equal(server.SpanId, rabbitPublish.ParentSpanId);
        Assert.Equal(rabbitPublish.SpanId, worker.ParentSpanId);
        Assert.Equal(nameof(BindRequestStatus.Rejected), worker.GetTagItem("underwriting.bind.status"));
        Assert.Equal(0, worker.GetTagItem("underwriting.bind.retry_count"));
        Assert.NotEqual(ActivityStatusCode.Error, worker.Status);
        Assert.Equal(worker.SpanId, kafkaPublish.ParentSpanId);
        Assert.Equal(new[] { "underwriting-audit", "underwriting-portfolio" },
            consumers.Select(span => span.GetTagItem("messaging.consumer.group.name") as string).Order());
        Assert.All(consumers, span =>
        {
            Assert.Equal(kafkaPublish.SpanId, span.ParentSpanId);
            Assert.Equal(UnderwritingEventTypes.ControlsEvaluated, span.GetTagItem("underwriting.event.type"));
            Assert.Equal(kafkaPublish.GetTagItem("messaging.message.id"), span.GetTagItem("messaging.message.id"));
        });
        Assert.Equal(6, spans.Select(span => span.SpanId).Distinct().Count());

        var final = Assert.IsType<BindStatus>(
            await client.GetFromJsonAsync<BindStatus>($"/bind-requests/{accepted.RequestId}", token));
        Assert.Equal(nameof(BindRequestStatus.Rejected), final.Status);
        await using var database = fixture.CreateContext();
        Assert.False(await database.Policies.AnyAsync(row => row.BindRequestId == accepted.RequestId, token));
        var audit = await database.AuditEntries.SingleAsync(
            row => row.EventId == Guid.Parse((string)kafkaPublish.GetTagItem("messaging.message.id")!), token);
        var evaluation = Assert.IsType<ControlsEvaluatedV1>(audit.Payload.Deserialize<ControlsEvaluatedV1>(JsonSerializerOptions.Web));
        Assert.Equal(accepted.RequestId, evaluation.BindRequestId);
        Assert.Equal("Bind", evaluation.Stage);
        Assert.Equal("Failed", evaluation.OverallStatus);
        Assert.Contains(evaluation.Checks, check => check.Code == "RISK_LOCATION_COUNTRY" && check.Status == "Failed");
        Assert.False(await database.AuditEntries.AnyAsync(row => row.SubmissionId == submissionId &&
            row.EventType == UnderwritingEventTypes.PolicyBound, token));
        Assert.Equal(0L, await fixture.GetMongoDatabase()
            .GetCollection<BoundPolicyReadDocument>(MongoPortfolioReadModel.CollectionName)
            .CountDocumentsAsync(row => row.SubmissionId == submissionId, cancellationToken: token));

        output.WriteLine($"Rejected TraceId={traceId} passed through the worker and both Kafka consumers with no issued policy.");
    }

    private sealed record SubmissionVersion(int Version);
    private sealed record BindStatus(int RequestId, string Status);
}
