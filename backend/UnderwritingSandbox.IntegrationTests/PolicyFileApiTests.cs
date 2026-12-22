using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using UnderwritingSandbox.Application.Policies;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.PostBind;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PolicyFileApiTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    private static readonly byte[] PdfContent = "%PDF-1.7\n%%EOF"u8.ToArray();

    [Fact]
    public async Task ClosesOnlyAfterBothTasksAreCompleteAndPreservesTheOriginalClosureTime()
    {
        await using var api = new PolicyApiFactory(database.ConnectionString);
        using var client = api.CreateClient();
        var policyId = await CreatePolicyAsync();
        var root = $"/api/policies/{policyId}";
        var original = Assert.IsType<PolicyFileDetails>(await client.GetFromJsonAsync<PolicyFileDetails>(root + "/file"));
        var rationale = Assert.Single(original.PostBindTasks, task => task.Type == "UnderwritingRationale");
        var document = Assert.Single(original.PostBindTasks, task => task.Type == "UploadDocumentation");
        await AssertOpenTasksAsync(client, root, rationale.Id, document.Id);

        var uploadPath = $"{root}/post-bind-tasks/{document.Id}/document";
        using var firstUpload = CreateUpload("wording.pdf", PdfContent);
        using var secondUpload = CreateUpload("replacement.pdf", PdfContent);
        using var uploaded = await client.PutAsync(uploadPath, firstUpload);
        using var repeatedUpload = await client.PutAsync(uploadPath, secondUpload);
        Assert.Equal(HttpStatusCode.NoContent, uploaded.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, repeatedUpload.StatusCode);
        await AssertOpenTasksAsync(client, root, rationale.Id);

        var rationalePath = $"{root}/post-bind-tasks/{rationale.Id}/rationale";
        using var completed = await client.PutAsJsonAsync(rationalePath, new { rationale = "  Klijent testira oporavak. " });
        Assert.Equal(HttpStatusCode.NoContent, completed.StatusCode);

        using var closing = await client.PostAsync(root + "/file/close", null);
        using var repeated = await client.PostAsync(root + "/file/close", null);
        Assert.Equal(HttpStatusCode.OK, closing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var closed = Assert.IsType<ClosedFile>(await closing.Content.ReadFromJsonAsync<ClosedFile>());
        Assert.Equal(closed, await repeated.Content.ReadFromJsonAsync<ClosedFile>());

        var file = Assert.IsType<PolicyFileDetails>(await client.GetFromJsonAsync<PolicyFileDetails>(root + "/file"));
        Assert.Equal(closed.FileClosedAt, file.FileClosedAt);
        Assert.All(file.PostBindTasks, task =>
        {
            Assert.Equal("Completed", task.Status);
            Assert.NotNull(task.CompletedAt);
        });
        Assert.Equal("Klijent testira oporavak.", file.PostBindTasks.Single(task => task.Id == rationale.Id).Rationale);
        Assert.Equal("wording.pdf", file.PostBindTasks.Single(task => task.Id == document.Id).DocumentFileName);

        var listed = await client.GetFromJsonAsync<IssuedPolicy[]>("/api/policies");
        var policy = Assert.Single(listed!, item => item.PolicyId == policyId);
        Assert.Equal(policy.SubmissionId, file.SubmissionId);
        Assert.Equal(policy.QuoteId, file.QuoteId);
        Assert.Equal(policy.QuoteOptionId, file.QuoteOptionId);
        Assert.Equal(closed.FileClosedAt, policy.FileClosedAt);
        Assert.All(policy.PostBindTasks, task => Assert.Equal("Completed", task.Status));

        await using var context = database.CreateContext();
        var storedDocument = await context.PostBindTaskDocuments.SingleAsync(row => row.TaskId == document.Id);
        Assert.Equal(PdfContent, storedDocument.Content);
    }

    [Fact]
    public async Task RejectsInvalidEvidenceAndTasksFromAnotherPolicy()
    {
        await using var api = new PolicyApiFactory(database.ConnectionString);
        using var client = api.CreateClient();
        var policyId = await CreatePolicyAsync();
        var legacyPolicyId = await CreatePolicyAsync(createTasks: false);
        var root = $"/api/policies/{policyId}";
        var file = Assert.IsType<PolicyFileDetails>(await client.GetFromJsonAsync<PolicyFileDetails>(root + "/file"));
        var rationale = Assert.Single(file.PostBindTasks, task => task.Type == "UnderwritingRationale");
        var document = Assert.Single(file.PostBindTasks, task => task.Type == "UploadDocumentation");

        using var blank = await client.PutAsJsonAsync($"{root}/post-bind-tasks/{rationale.Id}/rationale",
            new { rationale = " " });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);

        using var wrongType = await client.PutAsJsonAsync($"{root}/post-bind-tasks/{document.Id}/rationale",
            new { rationale = "Not the right task" });
        Assert.Equal(HttpStatusCode.Conflict, wrongType.StatusCode);

        using var wrongPolicy = await client.PutAsJsonAsync(
            $"/api/policies/{legacyPolicyId}/post-bind-tasks/{rationale.Id}/rationale", new { rationale = "Some text" });
        Assert.Equal(HttpStatusCode.NotFound, wrongPolicy.StatusCode);

        var uploadPath = $"{root}/post-bind-tasks/{document.Id}/document";
        using var invalidPdf = CreateUpload("wording.pdf", "not a PDF"u8.ToArray());
        using var invalid = await client.PutAsync(uploadPath, invalidPdf);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using var largePdf = CreateUpload("large.pdf", new byte[5 * 1024 * 1024 + 1]);
        using var tooLarge = await client.PutAsync(uploadPath, largePdf);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);

        using var unsupported = await client.PutAsJsonAsync(uploadPath, new { file = "wording.pdf" });
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);

        await AssertOpenTasksAsync(client, root, rationale.Id, document.Id);
        await AssertOpenTasksAsync(client, $"/api/policies/{legacyPolicyId}");
    }

    private async Task<int> CreatePolicyAsync(bool createTasks = true)
    {
        await using var context = database.CreateContext();
        var submission = new Submission(new Broker("Policy file API broker"), new Insured("Policy file API insured"),
            "Cyber", 200_000m, new DateOnly(2027, 1, 1));
        context.Submissions.Add(submission);
        await context.SaveChangesAsync();

        var quote = new Quote(submission.Id, 30_000m, 200_000m, 500m);
        context.Quotes.Add(quote);
        await context.SaveChangesAsync();

        var issuedAt = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        var request = new BindRequest(quote.Options[0].Id, issuedAt);
        request.StartChecking();
        request.Complete(issuedAt, []);
        context.BindRequests.Add(request);
        await context.SaveChangesAsync();

        var policy = new Policy(request.Id, issuedAt);
        context.Policies.Add(policy);
        await context.SaveChangesAsync();

        if (createTasks)
        {
            context.PostBindTasks.AddRange(PostBindTask.CreateForIssuedPolicy(policy.Id, policy.IssuedAt,
                quote.Options[0].Premium, rationalePremiumThreshold: 25_000m));
            await context.SaveChangesAsync();
        }

        return policy.Id;
    }

    private static MultipartFormDataContent CreateUpload(string fileName, byte[] content)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        return form;
    }

    private static async Task AssertOpenTasksAsync(HttpClient client, string root, params int[] expectedIds)
    {
        using var response = await client.PostAsync(root + "/file/close", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = Assert.IsType<ClosureConflict>(await response.Content.ReadFromJsonAsync<ClosureConflict>());
        Assert.Equal(expectedIds.Order(), conflict.OpenTasks.Select(task => task.Id).Order());
    }

    private sealed record ClosureConflict(OpenTask[] OpenTasks);
    private sealed record OpenTask(int Id, string Type, DateTimeOffset DueAt);
    private sealed record ClosedFile(DateTimeOffset FileClosedAt);

    private sealed class PolicyApiFactory(string connectionString) : WebApplicationFactory<Program>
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
