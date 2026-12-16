using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindFlowTests(BindApiFixture fixture) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task AcceptedBindIssuesOnePolicyAndDispatchesItsEventWhenTheTopicIsAvailable()
    {
        using var client = fixture.CreateClient();
        var (submissionId, quoteId, optionId) = await CreateEligibleQuoteAsync(client);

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

        await using var context = fixture.CreateContext();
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

        var pending = await context.UnderwritingOutboxMessages.AsNoTracking().SingleAsync();
        Assert.Null(pending.PublishedAt);

        // The policy can be issued while Kafka cannot accept messages for the missing topic.
        using var admin = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers
        }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification
        {
            Name = BindApiFixture.EventsTopic, NumPartitions = 3, ReplicationFactor = 1
        }], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers,
            GroupId = $"bind-integration-{Guid.NewGuid():N}",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        }).Build();
        consumer.Subscribe(BindApiFixture.EventsTopic);
        var received = consumer.Consume(deadline.Token).Message;

        var policyBound = Assert.IsType<UnderwritingEvent<PolicyBoundV1>>(
            JsonSerializer.Deserialize<UnderwritingEvent<PolicyBoundV1>>(received.Value, JsonSerializerOptions.Web));
        Assert.Equal(pending.EventId, policyBound.EventId);
        Assert.Equal(pending.PartitionKey, received.Key);
        Assert.Equal(UnderwritingEventTypes.PolicyBound, policyBound.EventType);
        Assert.Equal(1, policyBound.Version);
        Assert.Equal(submissionId, policyBound.SubmissionId);
        Assert.Equal(new PolicyBoundV1(policy.Id, request.Id, quoteId, optionId, "EUROPE", "Cyber", 100_000m),
            policyBound.Payload);

        // Kafka delivery can be observed by the consumer just before PostgreSQL commits PublishedAt.
        while (!await context.UnderwritingOutboxMessages.AnyAsync(row =>
                   row.EventId == pending.EventId && row.PublishedAt != null, deadline.Token))
            await Task.Delay(TimeSpan.FromMilliseconds(200), deadline.Token);
    }

    private static async Task<(int SubmissionId, int QuoteId, int OptionId)> CreateEligibleQuoteAsync(HttpClient client)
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

        var review = await GetAsync<CustomerReviewResponse>(client, "/api/customers/review");
        var customer = Assert.Single(review.Pending, row => row.Name == insuredName);
        using var verification = await client.PostAsync($"/api/customers/{customer.Id}/verify", content: null);
        await AssertStatusAsync(verification, HttpStatusCode.NoContent);

        var sanctions = await GetAsync<SanctionsReviewResponse>(client, root + "/sanctions/review");
        using var attestation = await client.PostAsJsonAsync(root + "/sanctions/attestation", new { sanctions.Snapshot });
        await AssertStatusAsync(attestation, HttpStatusCode.NoContent);

        using var quoteResponse = await client.PostAsJsonAsync(root + "/quotes",
            new { premium = 2_000, limit = 100_000, deductible = 100 });
        var quote = await ReadAsync<QuoteResponse>(quoteResponse, HttpStatusCode.Created);
        return (submission.Id, quote.Id, Assert.Single(quote.Options).Id);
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
