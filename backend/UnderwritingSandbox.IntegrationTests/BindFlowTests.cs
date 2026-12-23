using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Application.Policies;
using UnderwritingSandbox.Domain.Binds;
using Xunit.Abstractions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindFlowTests(BindApiFixture fixture, ITestOutputHelper output) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task BindCommitsDuringKafkaOutageAndPublishesItsEventsAfterBrokerRestart()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var bootstrap = fixture.KafkaBootstrapServers;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrap }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification
        {
            Name = BindApiFixture.EventsTopic, NumPartitions = 3, ReplicationFactor = 1
        }], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });

        using var client = fixture.CreateClient();
        var (submissionId, brokerId, quoteId, firstOptionId, optionId) = await CreateEligibleQuoteAsync(client);
        Assert.Empty(await GetAsync<IssuedPolicy[]>(client, "/api/policies"));
        await using var context = fixture.CreateContext();
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = bootstrap,
            GroupId = $"bind-integration-{Guid.NewGuid():N}",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        }).Build();
        consumer.Subscribe(BindApiFixture.EventsTopic);

        var received = new List<UnderwritingEvent<JsonElement>>();
        var offsets = new List<TopicPartitionOffset>();
        ReadEvents(5);
        await WaitForPublishedAsync();
        output.WriteLine("Before outage: all five submission and quote rows have PublishedAt.");

        await fixture.StopKafkaAsync(deadline.Token);
        output.WriteLine("Kafka container stopped. Sending the Bind request.");

        using var accepted = await client.PostAsync(
            $"/submissions/{submissionId}/quotes/{quoteId}/options/{optionId}/bind", content: null);
        var bind = await ReadAsync<BindResponse>(accepted, HttpStatusCode.Accepted);
        Assert.Equal(nameof(BindRequestStatus.Requested), bind.Status);
        Assert.Equal(optionId, bind.QuoteOptionId);
        Assert.Equal($"/bind-requests/{bind.RequestId}", accepted.Headers.Location?.OriginalString);

        var bound = await WaitForBoundAsync(client, accepted.Headers.Location!);
        Assert.Equal(bind.RequestId, bound.RequestId);
        Assert.Equal(optionId, bound.QuoteOptionId);
        Assert.NotNull(bound.CompletedAt);

        var request = await context.BindRequests.SingleAsync(row => row.Id == bind.RequestId);
        var policy = Assert.Single(await context.Policies.Where(row => row.BindRequestId == request.Id).ToListAsync());
        var inbox = Assert.Single(await context.InboxMessages.Where(row => row.BindRequestId == request.Id).ToListAsync());
        var outbox = await context.OutboxMessages.SingleAsync(row => row.BindRequestId == request.Id);

        Assert.Equal(BindRequestStatus.Bound, request.Status);
        Assert.Equal(optionId, request.QuoteOptionId);
        Assert.Equal(bound.CompletedAt, request.CompletedAt);
        Assert.Equal(request.CompletedAt, policy.IssuedAt);
        Assert.Equal(request.CompletedAt, inbox.ProcessedAt);
        Assert.Equal(outbox.MessageId, inbox.MessageId);
        var listedPolicy = Assert.Single(await GetAsync<IssuedPolicy[]>(client, "/api/policies"));
        Assert.Equal(new IssuedPolicy(policy.Id, "Bind E2E Test Customer", "Adria Brokers", policy.IssuedAt,
            120_000m, submissionId, quoteId, optionId, listedPolicy.PostBindTasks), listedPolicy);
        Assert.Equal(new[] { "UnderwritingRationale", "UploadDocumentation" },
            listedPolicy.PostBindTasks.Select(task => task.Type).Order(StringComparer.Ordinal));
        Assert.All(listedPolicy.PostBindTasks, task =>
        {
            Assert.True(task.Id > 0);
            Assert.Equal(policy.IssuedAt.AddDays(21), task.DueAt);
            Assert.Equal("Open", task.Status);
        });

        var pending = await context.UnderwritingOutboxMessages.AsNoTracking().OrderBy(row => row.Id).ToListAsync();
        Assert.Equal(7, pending.Count);
        Assert.All(pending.Take(5), row => Assert.NotNull(row.PublishedAt));
        Assert.All(pending.Skip(5), row => Assert.Null(row.PublishedAt));
        Assert.Equal(ErrorCode.Local_MsgTimedOut, await fixture.WaitForKafkaPublishFailureAsync(deadline.Token));
        Assert.Equal(2, await context.UnderwritingOutboxMessages.CountAsync(row => row.PublishedAt == null, deadline.Token));
        output.WriteLine($"Kafka publish timed out. Bind #{request.Id} is {request.Status}; policy #{policy.Id} is committed.");
        output.WriteLine("Bind controls and PolicyBound are still pending in PostgreSQL.");

        await fixture.StartKafkaAsync(deadline.Token);
        Assert.Equal(bootstrap, fixture.KafkaBootstrapServers);
        output.WriteLine("Kafka container restarted. Waiting for outbox retry without restarting the API.");
        ReadEvents(2);
        await WaitForPublishedAsync();

        for (var index = 0; index < pending.Count; index++)
        {
            Assert.Equal(pending[index].EventId, received[index].EventId);
            Assert.Equal(offsets[0].Partition, offsets[index].Partition);
            Assert.Equal(offsets[0].Offset.Value + index, offsets[index].Offset.Value);
        }

        Assert.Collection(received,
            item =>
            {
                Assert.Equal(UnderwritingEventTypes.SubmissionCreated, item.EventType);
                Assert.Equal(new SubmissionCreatedV1(brokerId, "Cyber"), item.Payload.Deserialize<SubmissionCreatedV1>(JsonSerializerOptions.Web));
            },
            item => AssertEvaluation(item, "Quote", "Failed", null, null),
            item => AssertEvaluation(item, "Quote", "Passed", quoteId, firstOptionId),
            item =>
            {
                Assert.Equal(UnderwritingEventTypes.QuoteIssued, item.EventType);
                Assert.Equal(new QuoteIssuedV1(quoteId, firstOptionId), item.Payload.Deserialize<QuoteIssuedV1>(JsonSerializerOptions.Web));
            },
            item => AssertEvaluation(item, "Quote", "Passed", quoteId, optionId),
            item => AssertEvaluation(item, "Bind", "Passed", quoteId, optionId, request.Id),
            item =>
            {
                Assert.Equal(UnderwritingEventTypes.PolicyBound, item.EventType);
                Assert.Equal(new PolicyBoundV1(policy.Id, request.Id, quoteId, optionId, "EUROPE", "Cyber", 120_000m),
                    item.Payload.Deserialize<PolicyBoundV1>(JsonSerializerOptions.Web));
            });

        Assert.Equal(1, await context.Policies.CountAsync(row => row.BindRequestId == request.Id, deadline.Token));
        output.WriteLine("After recovery: all seven rows are published; exactly one policy exists for the Bind request.");

        var legacyIssuedAt = policy.IssuedAt.AddDays(-30);
        var legacyRequest = new BindRequest(firstOptionId, legacyIssuedAt);
        legacyRequest.StartChecking();
        legacyRequest.Complete(legacyIssuedAt, []);
        context.BindRequests.Add(legacyRequest);
        await context.SaveChangesAsync(deadline.Token);

        var legacyPolicy = new Policy(legacyRequest.Id, legacyIssuedAt);
        context.Policies.Add(legacyPolicy);
        await context.SaveChangesAsync(deadline.Token);

        var issuedPolicies = await GetAsync<IssuedPolicy[]>(client, "/api/policies");
        Assert.Equal(new[] { policy.Id, legacyPolicy.Id }, issuedPolicies.Select(item => item.PolicyId));
        Assert.Equal(listedPolicy.PostBindTasks.ToArray(), issuedPolicies[0].PostBindTasks.ToArray());
        Assert.Empty(issuedPolicies[1].PostBindTasks);

        void ReadEvents(int count)
        {
            for (var index = 0; index < count; index++)
            {
                var record = consumer.Consume(deadline.Token);
                var item = Assert.IsType<UnderwritingEvent<JsonElement>>(
                    JsonSerializer.Deserialize<UnderwritingEvent<JsonElement>>(record.Message.Value, JsonSerializerOptions.Web));
                using var document = JsonDocument.Parse(record.Message.Value);
                Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
                Assert.Equal(submissionId, item.SubmissionId);
                Assert.Equal(item.PartitionKey, record.Message.Key);
                received.Add(item);
                offsets.Add(record.TopicPartitionOffset);

                var detail = item.EventType == UnderwritingEventTypes.ControlsEvaluated
                    ? $" {item.Payload.GetProperty("stage").GetString()}/{item.Payload.GetProperty("overallStatus").GetString()}"
                    : "";
                output.WriteLine($"Partition {record.Partition.Value}, offset {record.Offset.Value}, key {record.Message.Key}: {item.EventType}{detail} (v1)");
            }
        }

        async Task WaitForPublishedAsync()
        {
            // The consumer can see the record just before PostgreSQL commits PublishedAt.
            while (await context.UnderwritingOutboxMessages.AnyAsync(row => row.PublishedAt == null, deadline.Token))
                await Task.Delay(TimeSpan.FromMilliseconds(200), deadline.Token);
        }
    }

    private static void AssertEvaluation(UnderwritingEvent<JsonElement> item, string stage, string status,
        int? quoteId, int? optionId, int? bindRequestId = null)
    {
        Assert.Equal(UnderwritingEventTypes.ControlsEvaluated, item.EventType);
        var report = Assert.IsType<ControlsEvaluatedV1>(item.Payload.Deserialize<ControlsEvaluatedV1>(JsonSerializerOptions.Web));
        Assert.Equal(stage, report.Stage);
        Assert.Equal(status, report.OverallStatus);
        Assert.Equal(quoteId, report.QuoteId);
        Assert.Equal(optionId, report.QuoteOptionId);
        Assert.Equal(bindRequestId, report.BindRequestId);
        Assert.Contains(report.Checks, check => check.Code == "CUSTOMER_VALIDATION" && check.Status == status);
    }

    internal static async Task<(int SubmissionId, int BrokerId, int QuoteId, int FirstOptionId, int OptionId)>
        CreateEligibleQuoteAsync(HttpClient client)
    {
        const string insuredName = "Bind E2E Test Customer";
        var brokers = await GetAsync<BrokerResponse[]>(client, "/brokers");
        var broker = Assert.Single(brokers, row => row.Name == "Adria Brokers");

        using var submissionResponse = await client.PostAsJsonAsync("/submissions", new
        {
            insuredName,
            brokerId = broker.Id,
            classOfBusiness = "Cyber",
            limit = 100_000,
            inceptionDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            proposedInsurerLegalEntityCode = "DEMO_ADRIA_EUROPE",
            riskLocations = new[] { new { name = "Sarajevo", countryCode = "BA" } }
        });
        var submission = await ReadAsync<IdResponse>(submissionResponse, HttpStatusCode.Created);
        var root = $"/submissions/{submission.Id}";
        var quoteInput = new { premium = 2_000, limit = 100_000, deductible = 100 };

        using var preview = await client.GetAsync(root + "/controls?stage=Quote");
        await AssertStatusAsync(preview, HttpStatusCode.OK);
        using var blocked = await client.PostAsJsonAsync(root + "/quotes", quoteInput);
        await AssertStatusAsync(blocked, HttpStatusCode.Conflict);

        var review = await GetAsync<CustomerReviewResponse>(client, "/api/customers/review");
        var customer = Assert.Single(review.Pending, row => row.Name == insuredName);
        using var verification = await client.PostAsync($"/api/customers/{customer.Id}/verify", content: null);
        await AssertStatusAsync(verification, HttpStatusCode.NoContent);

        var sanctions = await GetAsync<SanctionsReviewResponse>(client, root + "/sanctions/review");
        using var attestation = await client.PostAsJsonAsync(root + "/sanctions/attestation", new { sanctions.Snapshot });
        await AssertStatusAsync(attestation, HttpStatusCode.NoContent);

        using var quoteResponse = await client.PostAsJsonAsync(root + "/quotes", quoteInput);
        var quote = await ReadAsync<QuoteResponse>(quoteResponse, HttpStatusCode.Created);

        using var added = await client.PostAsJsonAsync($"{root}/quotes/{quote.Id}/options",
            new { premium = 30_000, limit = 120_000, deductible = 150 });
        var option = await ReadAsync<IdResponse>(added, HttpStatusCode.Created);
        return (submission.Id, broker.Id, quote.Id, Assert.Single(quote.Options).Id, option.Id);
    }

    private static async Task<BindResponse> WaitForBoundAsync(HttpClient client, Uri statusUrl)
    {
        var timeout = TimeSpan.FromSeconds(20);
        using var deadline = new CancellationTokenSource(timeout);
        string? lastStatus = null;

        try
        {
            while (true)
            {
                using var response = await client.GetAsync(statusUrl, deadline.Token);
                var status = await ReadAsync<BindResponse>(response, HttpStatusCode.OK, deadline.Token);
                lastStatus = status.Status;
                if (status.Status == nameof(BindRequestStatus.Bound))
                    return status;

                Assert.True(status.Status is nameof(BindRequestStatus.Requested) or nameof(BindRequestStatus.Checking),
                    $"Bind finished as {status.Status}: {string.Join("; ", status.RejectionReasons)}");
                await Task.Delay(TimeSpan.FromMilliseconds(200), deadline.Token);
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            throw new TimeoutException($"Bind did not reach Bound within {timeout.TotalSeconds} seconds. Last status: {lastStatus ?? "unknown"}.");
        }
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        return await ReadAsync<T>(response, HttpStatusCode.OK);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected,
        CancellationToken cancellationToken = default)
    {
        await AssertStatusAsync(response, expected, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancellationToken)
            ?? throw new InvalidOperationException($"Expected a JSON response for {response.RequestMessage?.RequestUri}.");
    }

    private static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected,
        CancellationToken cancellationToken = default)
    {
        if (response.StatusCode != expected)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            Assert.Fail($"{response.RequestMessage} returned {(int)response.StatusCode}, expected {(int)expected}. Body: {body}");
        }
    }

    private sealed record BrokerResponse(int Id, string Name);
    private sealed record IdResponse(int Id);
    private sealed record CustomerReviewResponse(CustomerResponse[] Pending);
    private sealed record CustomerResponse(int Id, string Name);
    private sealed record SanctionsReviewResponse(string Snapshot);
    private sealed record QuoteResponse(int Id, IdResponse[] Options);
    private sealed record BindResponse(int RequestId, int QuoteOptionId, string Status, DateTimeOffset? CompletedAt,
        string[] RejectionReasons);
}
