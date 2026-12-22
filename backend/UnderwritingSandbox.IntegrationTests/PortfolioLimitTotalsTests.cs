using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Application.Portfolio;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Binds;
using UnderwritingSandbox.Infrastructure.Portfolio;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PortfolioLimitTotalsTests(BindApiFixture fixture) : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task MongoTotalsMatchPostgresIssuedPoliciesByRegionAndClass()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        using var admin = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers
        }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification
        {
            Name = BindApiFixture.EventsTopic, NumPartitions = 3, ReplicationFactor = 1
        }], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });

        using var client = fixture.CreateClient();
        await using var context = fixture.CreateContext();
        var mongo = fixture.GetMongoDatabase();
        var portfolio = new MongoPortfolioReadModel(mongo);
        var documents = mongo.GetCollection<BoundPolicyReadDocument>(MongoPortfolioReadModel.CollectionName);
        Assert.Empty(await portfolio.ListTotalsAsync(token));

        var clock = TimeProvider.System;
        var store = new EfBindRequestStore(context, clock, Options.Create(new BindProcessingOptions()));

        await SaveOutcomeAsync("EUROPE", "Cyber", 100_000.25m, approved: true);
        await SaveOutcomeAsync("EUROPE", "Cyber", 50_000.75m, approved: true);
        await SaveOutcomeAsync("EUROPE", "Property", 200_000m, approved: true);
        await SaveOutcomeAsync("NORTH_AMERICA", "Cyber", 300_000m, approved: true);
        await SaveOutcomeAsync("EUROPE", "Cyber", 999_999m, approved: false);

        Assert.Equal(1, await context.BindRequests.CountAsync(row => row.Status == BindRequestStatus.Rejected, token));
        var policyCount = await context.Policies.CountAsync(token);
        Assert.Equal(4, policyCount);

        while (await documents.CountDocumentsAsync(FilterDefinition<BoundPolicyReadDocument>.Empty,
                   cancellationToken: token) < policyCount)
            await Task.Delay(TimeSpan.FromMilliseconds(200), token);

        // Region-at-bind lives in the PostgreSQL outbox payload. The amounts and classes come from the relational tables.
        var sqlTotals = await context.Database.SqlQueryRaw<PortfolioLimitTotal>("""
            SELECT COALESCE(bound_event."Payload"->'payload'->>'region', '') AS "Region",
                   submission."ClassOfBusiness",
                   SUM(option."Limit") AS "TotalBoundLimit"
            FROM "Policies" AS policy
            JOIN "BindRequests" AS bind ON bind."Id" = policy."BindRequestId"
            JOIN "QuoteOptions" AS option ON option."Id" = bind."QuoteOptionId"
            JOIN "Quotes" AS quote ON quote."Id" = option."QuoteId"
            JOIN "Submissions" AS submission ON submission."Id" = quote."SubmissionId"
            LEFT JOIN "UnderwritingOutboxMessages" AS bound_event
                ON bound_event."Payload"->>'eventType' = 'PolicyBound'
                AND bound_event."Payload"->'payload'->>'policyId' = policy."Id"::text
            GROUP BY 1, 2
            ORDER BY 1, 2
            """).ToListAsync(token);

        Assert.Equal(new[]
        {
            new PortfolioLimitTotal("EUROPE", "Cyber", 150_001m),
            new PortfolioLimitTotal("EUROPE", "Property", 200_000m),
            new PortfolioLimitTotal("NORTH_AMERICA", "Cyber", 300_000m)
        }, sqlTotals);
        Assert.Equal(sqlTotals, await portfolio.ListTotalsAsync(token));

        async Task SaveOutcomeAsync(string region, string classOfBusiness, decimal limit, bool approved)
        {
            var submission = new Submission(new Broker("Portfolio test broker"), new Insured("Portfolio test insured"),
                classOfBusiness, 2_000_000m, new DateOnly(2027, 1, 1));
            context.Submissions.Add(submission);
            await context.SaveChangesAsync(token);

            var quote = new Quote(submission.Id, 1_000m, 1_000_000m, 100m);
            var option = quote.AddOption(1_000m, limit, 100m);
            context.Quotes.Add(quote);
            await context.SaveChangesAsync(token);

            var request = new BindRequest(option.Id, clock.GetUtcNow());
            request.StartChecking();
            context.BindRequests.Add(request);
            await context.SaveChangesAsync(token);

            BindEvaluation outcome = approved
                ? new BindEvaluation.Approved(submission.Id, quote.Id, region, classOfBusiness, option.Limit, option.Premium)
                : new BindEvaluation.Rejected(["Rejected by test control"]);
            Assert.True(await store.TrySaveOutcomeAsync(request, $"portfolio-test-{request.Id}", outcome, token));
        }
    }
}
