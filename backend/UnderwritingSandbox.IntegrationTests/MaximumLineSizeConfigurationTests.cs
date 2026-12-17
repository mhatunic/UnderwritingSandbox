using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class MaximumLineSizeConfigurationTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task LookupUsesBothNormalizedIdentifiersAndReturnsNullForMissingConfigurations()
    {
        await using var api = new ConfigurationApiFactory(database.ConnectionString, new Dictionary<string, string?>());
        using var client = api.CreateClient();
        var lookup = api.Services.GetRequiredService<IMaximumLineSizeLookup>();

        Assert.Equal(new MaximumLineSizeLimits(60m, 5_000_000m), lookup.Find(" demo_adria_europe ", " CYBER "));
        Assert.Equal(new MaximumLineSizeLimits(50m, 4_000_000m), lookup.Find("DEMO_ADRIA_EUROPE", "Property"));
        Assert.Equal(new MaximumLineSizeLimits(70m, 6_000_000m), lookup.Find("DEMO_ADRIA_NORTH", "Cyber"));
        Assert.Null(lookup.Find("DEMO_ADRIA_NORTH", "Property"));
        Assert.Null(lookup.Find(null, "Cyber"));
    }

    [Fact]
    public async Task ApiStartupRejectsDuplicateUnknownAndInvalidRules()
    {
        await using var api = new ConfigurationApiFactory(database.ConnectionString, new Dictionary<string, string?>
        {
            ["MaximumLineSize:Rules:1:LegalEntity"] = " demo_adria_europe ",
            ["MaximumLineSize:Rules:1:ClassOfBusiness"] = " cYbEr ",
            ["MaximumLineSize:Rules:2:LegalEntity"] = "DEMO_UNKNOWN",
            ["MaximumLineSize:Rules:2:ClassOfBusiness"] = " ",
            ["MaximumLineSize:Rules:2:OwnSharePercent"] = "101",
            ["MaximumLineSize:Rules:2:MaximumLine"] = "0"
        });

        var error = Assert.Throws<OptionsValidationException>(() => api.CreateClient());

        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:1 duplicates"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:LegalEntity"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:ClassOfBusiness"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:OwnSharePercent"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:MaximumLine"));
    }

    [Fact]
    public async Task QuoteCreationOptionAdditionAndBindEnforceTheMaximumForTheOptionBeingChecked()
    {
        await using var api = new ConfigurationApiFactory(database.ConnectionString, new Dictionary<string, string?>
        {
            ["MaximumLineSize:Rules:0:MaximumLine"] = "60000"
        });
        using var client = api.CreateClient();
        await using var context = database.CreateContext();
        const string insuredName = "Maximum Line Size Flow Customer";
        var broker = await context.Brokers.SingleAsync(row => row.Name == "Adria Brokers");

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
        Assert.Equal(HttpStatusCode.Created, submissionResponse.StatusCode);
        var submission = await submissionResponse.Content.ReadFromJsonAsync<IdResponse>();
        Assert.NotNull(submission);
        var root = $"/submissions/{submission.Id}";

        var insured = await context.Insureds.SingleAsync(row => row.Name == insuredName);
        using var verification = await client.PostAsync($"/api/customers/{insured.Id}/verify", content: null);
        Assert.Equal(HttpStatusCode.NoContent, verification.StatusCode);
        var sanctions = await client.GetFromJsonAsync<SanctionsReviewResponse>(root + "/sanctions/review");
        Assert.NotNull(sanctions);
        using var attestation = await client.PostAsJsonAsync(root + "/sanctions/attestation", new { sanctions.Snapshot });
        Assert.Equal(HttpStatusCode.NoContent, attestation.StatusCode);

        var oversized = new { premium = 2_000, limit = 120_000, deductible = 100 };
        using var rejectedQuote = await client.PostAsJsonAsync(root + "/quotes", oversized);
        await AssertLineConflictAsync(rejectedQuote, "Quote nije kreiran");
        Assert.False(await context.Quotes.AnyAsync(row => row.SubmissionId == submission.Id));

        using var created = await client.PostAsJsonAsync(root + "/quotes",
            new { premium = 2_000, limit = 100_000, deductible = 100 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var response = await created.Content.ReadFromJsonAsync<IdResponse>();
        Assert.NotNull(response);

        var quotePath = $"{root}/quotes/{response.Id}";
        using var rejectedOption = await client.PostAsJsonAsync(quotePath + "/options", oversized);
        await AssertLineConflictAsync(rejectedOption, "Opcija nije dodana");

        var quote = await context.Quotes.Include(row => row.Options).SingleAsync(row => row.Id == response.Id);
        Assert.Equal(100_000m, Assert.Single(quote.Options).Limit);

        // Simulate an option saved before the current maximum was introduced.
        var second = quote.AddOption(2_000m, 120_000m, 100m);
        await context.SaveChangesAsync();

        using var accepted = await client.PostAsync($"{quotePath}/options/{second.Id}/bind", content: null);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var bind = await accepted.Content.ReadFromJsonAsync<BindResponse>();
        Assert.NotNull(bind);

        var messageId = await context.OutboxMessages.Where(row => row.BindRequestId == bind.RequestId)
            .Select(row => row.MessageId).SingleAsync();
        await using var scope = api.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ProcessBindRequestHandler>();
        await handler.HandleAsync(new BindRequested(bind.RequestId), messageId, "EUROPE", CancellationToken.None);

        var request = await context.BindRequests.SingleAsync(row => row.Id == bind.RequestId);
        Assert.Equal(BindRequestStatus.Rejected, request.Status);
        Assert.StartsWith("MAXIMUM_LINE_SIZE:", Assert.Single(request.RejectionReasons));
        Assert.False(await context.Policies.AnyAsync(row => row.BindRequestId == request.Id));

        var evaluations = await context.UnderwritingOutboxMessages
            .Where(row => EF.Functions.JsonContains(row.Payload, """{"eventType":"ControlsEvaluated"}"""))
            .OrderBy(row => row.Id).Select(row => row.Payload).ToListAsync();
        var reports = evaluations
            .Select(json => JsonSerializer.Deserialize<UnderwritingEvent<ControlsEvaluatedV1>>(json, JsonSerializerOptions.Web)!)
            .Where(item => item.SubmissionId == submission.Id)
            .Select(item => item.Payload);
        Assert.Collection(reports,
            report => AssertLineOutcome(report, "Quote", "Failed", null, null),
            report => AssertLineOutcome(report, "Quote", "Passed", quote.Id, quote.Options[0].Id),
            report => AssertLineOutcome(report, "Quote", "Failed", quote.Id, null),
            report => AssertLineOutcome(report, "Bind", "Failed", quote.Id, second.Id));
    }

    private static async Task AssertLineConflictAsync(HttpResponseMessage response, string action)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.NotNull(body);
        Assert.Equal($"{action}. Naš udio u limitu (72000) premašuje maksimalnu liniju (60000).", body.Message);
    }

    private static void AssertLineOutcome(ControlsEvaluatedV1 report, string stage, string status,
        int? quoteId, int? optionId)
    {
        Assert.Equal(stage, report.Stage);
        Assert.Equal(status, report.OverallStatus);
        Assert.Equal(quoteId, report.QuoteId);
        Assert.Equal(optionId, report.QuoteOptionId);
        Assert.Equal(status, Assert.Single(report.Checks, check => check.Code == "MAXIMUM_LINE_SIZE").Status);
    }

    private sealed record ConflictResponse(string Message);
    private sealed record IdResponse(int Id);
    private sealed record BindResponse(int RequestId);
    private sealed record SanctionsReviewResponse(string Snapshot);

    private sealed class ConfigurationApiFactory(string connectionString, Dictionary<string, string?> overrides)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services => services.RemoveAll<IHostedService>());

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [HostDefaults.EnvironmentKey] = "Testing",
                ["ConnectionStrings:Underwriting"] = connectionString
            }).AddInMemoryCollection(overrides));
            return base.CreateHost(builder);
        }
    }
}
