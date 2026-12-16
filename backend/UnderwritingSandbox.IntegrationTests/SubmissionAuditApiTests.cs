using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using UnderwritingSandbox.Application.Audit;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Audit;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class SubmissionAuditApiTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task AuditShowsOnlyTheRequestedSubmissionInEventTimeAndInsertionOrder()
    {
        await using var api = new AuditApiFactory(database.ConnectionString);
        using var client = api.CreateClient();
        await using var context = database.CreateContext();
        var submission = CreateSubmission("Audit Customer");
        var other = CreateSubmission("Other Audit Customer");
        context.Submissions.AddRange(submission, other);
        await context.SaveChangesAsync();

        var store = new EfAuditEntryStore(context);
        var occurredAt = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
        var last = CreateEvent(submission.Id, occurredAt.AddMinutes(1), UnderwritingEventTypes.PolicyBound,
            new PolicyBoundV1(2, 3, 4, 5, "EUROPE", "Cyber", 100_000m));
        var first = CreateEvent(submission.Id, occurredAt, UnderwritingEventTypes.ControlsEvaluated,
            new ControlsEvaluatedV1("Quote", null, null, null, "Failed",
                [new ControlOutcomeV1("CUSTOMER_VALIDATION", "Failed", "Klijent čeka provjeru.", null)]));
        var tied = CreateEvent(submission.Id, occurredAt, UnderwritingEventTypes.QuoteIssued, new QuoteIssuedV1(4, 5));
        var unrelated = CreateEvent(other.Id, occurredAt, UnderwritingEventTypes.SubmissionCreated,
            new SubmissionCreatedV1(other.BrokerId, "Cyber"));

        foreach (var @event in new[] { last, first, unrelated, tied })
            Assert.True(await store.TryAppendAsync(@event, CancellationToken.None));

        var rows = await client.GetFromJsonAsync<AuditTrailEntry[]>($"/submissions/{submission.Id}/audit");
        Assert.NotNull(rows);
        Assert.Equal(new[] { first.EventId, tied.EventId, last.EventId }, rows.Select(row => row.EventId));
        Assert.All(rows, row => Assert.Equal(submission.Id, row.SubmissionId));
        Assert.Equal(first.ActorId, rows[0].ActorId);
        Assert.Equal(first.Version, rows[0].Version);
        Assert.Equal(first.OccurredAt, rows[0].OccurredAt);
        Assert.Equal("Failed", rows[0].Payload.GetProperty("checks")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task AuditDistinguishesAnEmptyTrailFromAMissingSubmissionAndProvidesNoWriteRoutes()
    {
        await using var api = new AuditApiFactory(database.ConnectionString);
        using var client = api.CreateClient();
        await using var context = database.CreateContext();
        var submission = CreateSubmission("Customer With No Audit");
        context.Submissions.Add(submission);
        await context.SaveChangesAsync();

        var path = $"/submissions/{submission.Id}/audit";
        var empty = await client.GetFromJsonAsync<AuditTrailEntry[]>(path);
        Assert.NotNull(empty);
        Assert.Empty(empty);

        using var missing = await client.GetAsync($"/submissions/{int.MaxValue}/audit");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        const int historicalSubmissionId = 100_000;
        var retained = CreateEvent(historicalSubmissionId, DateTimeOffset.UnixEpoch, UnderwritingEventTypes.SubmissionCreated,
            new SubmissionCreatedV1(3, "Cyber"));
        Assert.True(await new EfAuditEntryStore(context).TryAppendAsync(retained, CancellationToken.None));
        var history = await client.GetFromJsonAsync<AuditTrailEntry[]>($"/submissions/{historicalSubmissionId}/audit");
        Assert.NotNull(history);
        Assert.Equal(retained.EventId, Assert.Single(history).EventId);

        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
        {
            using var request = new HttpRequestMessage(method, path);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        }
    }

    private static Submission CreateSubmission(string insuredName) => new(new Broker("Audit broker"),
        new Insured(insuredName), "Cyber", 100_000m, new DateOnly(2027, 1, 1));

    private static UnderwritingEvent<JsonElement> CreateEvent<T>(int submissionId, DateTimeOffset occurredAt,
        string eventType, T payload) => new(Guid.NewGuid(), eventType, submissionId, occurredAt, "system:audit-test",
        JsonSerializer.SerializeToElement(payload, JsonSerializerOptions.Web));

    private sealed class AuditApiFactory(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services => services.RemoveAll<IHostedService>());

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [HostDefaults.EnvironmentKey] = "Testing",
                ["ConnectionStrings:Underwriting"] = connectionString
            }));
            return base.CreateHost(builder);
        }
    }
}
