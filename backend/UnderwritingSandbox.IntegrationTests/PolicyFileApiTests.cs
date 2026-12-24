using System.Text.Json;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Quartz;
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

    [Fact]
    public async Task PolicyFileShowsRemindersForTheMatchingTaskAndPolicy()
    {
        await using var api = new PolicyApiFactory(database.ConnectionString);
        using var client = api.CreateClient();
        var policyId = await CreatePolicyAsync();
        var otherPolicyId = await CreatePolicyAsync();
        var path = $"/api/policies/{policyId}/file";
        await using var context = database.CreateContext();
        var documentation = await context.PostBindTasks.SingleAsync(task =>
            task.PolicyId == policyId && task.Type == PostBindTaskType.UploadDocumentation);
        var otherTask = await context.PostBindTasks.FirstAsync(task => task.PolicyId == otherPolicyId);

        // Insert the reminders out of order to verify that the API sorts by reminder day.
        context.PostBindReminders.AddRange(
            new PostBindReminder(documentation.Id, 21, documentation.DueAt),
            new PostBindReminder(documentation.Id, 14, documentation.DueAt.AddDays(-6)),
            new PostBindReminder(otherTask.Id, 14, otherTask.DueAt.AddDays(-7)));
        await context.SaveChangesAsync();

        var file = Assert.IsType<PolicyFileDetails>(await client.GetFromJsonAsync<PolicyFileDetails>(path));
        var task = Assert.Single(file.PostBindTasks, item => item.Id == documentation.Id);
        Assert.Equal(new[]
        {
            new PolicyTaskReminder(14, documentation.DueAt.AddDays(-6)),
            new PolicyTaskReminder(21, documentation.DueAt)
        }, task.Reminders.ToArray());
        Assert.Empty(Assert.Single(file.PostBindTasks, item => item.Id != documentation.Id).Reminders);
    }

    [Fact]
    public async Task OverdueListUsesTheExactDeadlineAndDropsCompletedTasksWithoutWaitingForQuartz()
    {
        var now = new DateTimeOffset(2027, 1, 12, 10, 0, 0, TimeSpan.Zero);
        await using var api = new PolicyApiFactory(database.ConnectionString, new FixedClock(now));
        using var client = api.CreateClient();
        var overduePolicyId = await CreatePolicyAsync(issuedAt: now.AddDays(-21).AddMinutes(-1));
        var dueNowPolicyId = await CreatePolicyAsync(issuedAt: now.AddDays(-21));
        var futurePolicyId = await CreatePolicyAsync(issuedAt: now.AddDays(-21).AddMinutes(1));
        var targetPolicies = new[] { overduePolicyId, dueNowPolicyId, futurePolicyId };
        const string overduePath = "/api/policies/post-bind-tasks/overdue";

        var rows = await client.GetFromJsonAsync<OverduePostBindTask[]>(overduePath);
        Assert.NotNull(rows);
        async Task<PolicyFileDetails> GetFileAsync(int policyId) =>
            Assert.IsType<PolicyFileDetails>(await client.GetFromJsonAsync<PolicyFileDetails>($"/api/policies/{policyId}/file"));

        Assert.All((await GetFileAsync(overduePolicyId)).PostBindTasks, task => Assert.True(task.IsOverdue));
        Assert.All((await GetFileAsync(dueNowPolicyId)).PostBindTasks, task => Assert.False(task.IsOverdue));
        Assert.All((await GetFileAsync(futurePolicyId)).PostBindTasks, task => Assert.False(task.IsOverdue));

        var overdue = rows.Where(row => targetPolicies.Contains(row.PolicyId)).ToArray();
        Assert.Equal(2, overdue.Length);
        Assert.All(overdue, row =>
        {
            Assert.Equal(overduePolicyId, row.PolicyId);
            Assert.Equal(now.AddMinutes(-1), row.DueAt);
        });
        Assert.Equal(overdue.Select(row => row.TaskId).Order(), overdue.Select(row => row.TaskId));

        var rationale = Assert.Single(overdue, row => row.Type == "UnderwritingRationale");
        using var completed = await client.PutAsJsonAsync(
            $"/api/policies/{overduePolicyId}/post-bind-tasks/{rationale.TaskId}/rationale",
            new { rationale = "Review completed." });
        Assert.Equal(HttpStatusCode.NoContent, completed.StatusCode);

        var updated = await client.GetFromJsonAsync<OverduePostBindTask[]>(overduePath);
        Assert.NotNull(updated);
        var remaining = Assert.Single(updated, row => targetPolicies.Contains(row.PolicyId));
        Assert.Equal(overduePolicyId, remaining.PolicyId);
        Assert.Equal("UploadDocumentation", remaining.Type);
        var completedTask = Assert.Single((await GetFileAsync(overduePolicyId)).PostBindTasks, task => task.Id == rationale.TaskId);
        Assert.Equal("Completed", completedTask.Status);
        Assert.False(completedTask.IsOverdue);
    }

    [Fact]
    public async Task ListEndpointsPageByParentAndPreserveTheirExistingOrder()
    {
        var now = new DateTimeOffset(2027, 1, 12, 10, 0, 0, TimeSpan.Zero);
        await using var api = new PolicyApiFactory(database.ConnectionString, new FixedClock(now));
        using var client = api.CreateClient();
        for (var index = 0; index < 3; index++)
            await CreatePolicyAsync(issuedAt: now.AddDays(-23));

        foreach (var path in new[] { "/submissions", "/api/policies", "/api/policies/post-bind-tasks/overdue" })
        {
            var legacy = await client.GetFromJsonAsync<JsonElement>(path);
            Assert.Equal(JsonValueKind.Array, legacy.ValueKind);
            var id = path switch
            {
                "/api/policies" => "policyId",
                "/api/policies/post-bind-tasks/overdue" => "taskId",
                _ => "id"
            };
            var legacyIds = ReadIds(legacy, id);
            var first = await client.GetFromJsonAsync<JsonElement>(path + "?pageSize=1");
            var second = await client.GetFromJsonAsync<JsonElement>(path + "?page=2&pageSize=1");
            Assert.Equal(legacyIds.Length, first.GetProperty("totalCount").GetInt32());
            Assert.Equal(1, first.GetProperty("page").GetInt32());
            Assert.Equal(1, first.GetProperty("pageSize").GetInt32());
            Assert.Equal(legacyIds[0], Assert.Single(ReadIds(first.GetProperty("items"), id)));
            Assert.Equal(legacyIds[1], Assert.Single(ReadIds(second.GetProperty("items"), id)));

            var last = await client.GetFromJsonAsync<JsonElement>(path + $"?page={legacyIds.Length}&pageSize=1");
            Assert.Equal(legacyIds[^1], Assert.Single(ReadIds(last.GetProperty("items"), id)));

            var beyond = await client.GetFromJsonAsync<JsonElement>(path + "?page=2147483647&pageSize=100");
            Assert.Empty(beyond.GetProperty("items").EnumerateArray());
            Assert.Equal(legacyIds.Length, beyond.GetProperty("totalCount").GetInt32());

            var defaults = await client.GetFromJsonAsync<JsonElement>(path + "?page=1");
            Assert.Equal(20, defaults.GetProperty("pageSize").GetInt32());
            using var invalid = await client.GetAsync(path + "?page=0&pageSize=101");
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            var problem = await invalid.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(problem.GetProperty("errors").TryGetProperty("page", out _));
            Assert.True(problem.GetProperty("errors").TryGetProperty("pageSize", out _));

            var item = first.GetProperty("items")[0];
            if (path == "/submissions")
            {
                Assert.Equal("Policy file API broker", item.GetProperty("broker").GetString());
                Assert.False(item.TryGetProperty("riskLocations", out _));
                Assert.False(item.TryGetProperty("additionalParties", out _));
            }
            else if (path == "/api/policies")
            {
                Assert.Equal(legacy[0].GetProperty("postBindTasks").GetRawText(),
                    item.GetProperty("postBindTasks").GetRawText());
            }
        }

        static int[] ReadIds(JsonElement items, string property) =>
            items.EnumerateArray().Select(item => item.GetProperty(property).GetInt32()).ToArray();
    }

    [Fact]
    public async Task RegisteredQuartzJobRunsTheReminderStoreAndHasADailyUtcTrigger()
    {
        await using var api = new PolicyApiFactory(database.ConnectionString);
        var policyId = await CreatePolicyAsync(issuedAt: DateTimeOffset.UtcNow.AddDays(-15));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        var scheduler = await api.Services.GetRequiredService<ISchedulerFactory>().GetScheduler(token);
        var trigger = Assert.IsAssignableFrom<ICronTrigger>(
            await scheduler.GetTrigger(new TriggerKey("daily-post-bind-reminders"), token));
        Assert.Equal("0 0 8 * * ?", trigger.CronExpressionString);
        Assert.Equal(TimeZoneInfo.Utc.Id, trigger.TimeZone.Id);

        await scheduler.Start(token);
        try
        {
            await scheduler.TriggerJob(trigger.JobKey, token);
            await using var context = database.CreateContext();
            var reminders =
                from reminder in context.PostBindReminders
                join task in context.PostBindTasks on reminder.PostBindTaskId equals task.Id
                where task.PolicyId == policyId
                select reminder.ReminderDay;

            while (await reminders.CountAsync(token) < 2)
                await Task.Delay(TimeSpan.FromMilliseconds(50), token);

            Assert.Equal(new[] { 14, 14 }, await reminders.ToListAsync(token));
        }
        finally
        {
            await scheduler.Shutdown(waitForJobsToComplete: true);
        }
    }

    private async Task<int> CreatePolicyAsync(bool createTasks = true, DateTimeOffset? issuedAt = null)
    {
        await using var context = database.CreateContext();
        var submission = new Submission(new Broker("Policy file API broker"), new Insured("Policy file API insured"),
            "Cyber", 200_000m, new DateOnly(2027, 1, 1));
        context.Submissions.Add(submission);
        await context.SaveChangesAsync();

        var quote = new Quote(submission.Id, 30_000m, 200_000m, 500m);
        context.Quotes.Add(quote);
        await context.SaveChangesAsync();

        var bindTime = issuedAt ?? new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        var request = new BindRequest(quote.Options[0].Id, bindTime);
        request.StartChecking();
        request.Complete(bindTime, []);
        context.BindRequests.Add(request);
        await context.SaveChangesAsync();

        var policy = new Policy(request.Id, bindTime);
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

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class PolicyApiFactory(string connectionString, TimeProvider? timeProvider = null)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                if (timeProvider is not null)
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton(timeProvider);
                }
            });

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
