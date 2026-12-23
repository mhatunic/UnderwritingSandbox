using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.PostBind;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Persistence;
using UnderwritingSandbox.Infrastructure.PostBind;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PostBindTaskPersistenceTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task PersistsTwoTaskTypesPerPolicyAndRejectsADuplicateType()
    {
        await using var context = database.CreateContext();
        var policy = await CreatePolicyWithTasksAsync(context);

        var tasks = await context.PostBindTasks.AsNoTracking().Where(task => task.PolicyId == policy.Id)
            .ToListAsync();
        Assert.Equal(new[] { PostBindTaskType.UploadDocumentation, PostBindTaskType.UnderwritingRationale },
            tasks.Select(task => task.Type).Order());
        Assert.All(tasks, task => Assert.Equal(policy.IssuedAt.AddDays(21), task.DueAt));

        context.PostBindTasks.AddRange(PostBindTask.CreateForIssuedPolicy(policy.Id, policy.IssuedAt,
            boundOptionPremium: 0m, rationalePremiumThreshold: 25_000m));
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("IX_PostBindTasks_PolicyId_Type", postgres.ConstraintName);
    }

    [Fact]
    public async Task RejectsATaskForAMissingPolicy()
    {
        await using var context = database.CreateContext();
        context.PostBindTasks.AddRange(PostBindTask.CreateForIssuedPolicy(int.MaxValue,
            DateTimeOffset.UnixEpoch, boundOptionPremium: 0m, rationalePremiumThreshold: 25_000m));

        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
        Assert.Equal("FK_PostBindTasks_Policies_PolicyId", postgres.ConstraintName);
    }

    [Fact]
    public async Task ReloadsCompletedTasksDocumentAndClosedFileFromPostgres()
    {
        byte[] content = "%PDF-1.7\n%%EOF"u8.ToArray();
        await using var writer = database.CreateContext();
        var policy = await CreatePolicyWithTasksAsync(writer);
        var tasks = await writer.PostBindTasks.Where(task => task.PolicyId == policy.Id).ToListAsync();
        var rationale = tasks.Single(task => task.Type == PostBindTaskType.UnderwritingRationale);
        var documentation = tasks.Single(task => task.Type == PostBindTaskType.UploadDocumentation);
        var completedAt = policy.IssuedAt.AddDays(1);
        var closedAt = completedAt.AddHours(1);
        Assert.Null(policy.FileClosedAt);
        Assert.All(tasks, task => Assert.Null(task.CompletedAt));

        Assert.True(rationale.CompleteRationale("Klijent redovno testira oporavak.", completedAt));
        Assert.True(documentation.CompleteDocumentation("wording.pdf", completedAt));
        writer.PostBindTaskDocuments.Add(new PostBindTaskDocument(documentation.Id, content));
        await writer.SaveChangesAsync();

        Assert.IsType<PolicyFileClosureResult.Closed>(policy.CloseFile(tasks, closedAt));
        await writer.SaveChangesAsync();

        await using var reader = database.CreateContext();
        var storedPolicy = await reader.Policies.SingleAsync(row => row.Id == policy.Id);
        var storedTasks = await reader.PostBindTasks.Where(task => task.PolicyId == policy.Id).ToListAsync();
        Assert.Equal(closedAt, storedPolicy.FileClosedAt);
        Assert.All(storedTasks, task => Assert.Equal(completedAt, task.CompletedAt));
        Assert.Equal("Klijent redovno testira oporavak.", storedTasks.Single(task => task.Id == rationale.Id).Rationale);
        Assert.Equal("wording.pdf", storedTasks.Single(task => task.Id == documentation.Id).DocumentFileName);
        var document = await reader.PostBindTaskDocuments.AsNoTracking().SingleAsync(row => row.TaskId == documentation.Id);
        Assert.Equal(content, document.Content);

        reader.PostBindTaskDocuments.Add(new PostBindTaskDocument(documentation.Id, content));
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => reader.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("PK_PostBindTaskDocuments", postgres.ConstraintName);
    }

    [Fact]
    public async Task FailedDocumentInsertLeavesTheTaskOpen()
    {
        await using var writer = database.CreateContext();
        var policy = await CreatePolicyWithTasksAsync(writer);
        var task = await writer.PostBindTasks.SingleAsync(row =>
            row.PolicyId == policy.Id && row.Type == PostBindTaskType.UploadDocumentation);

        await writer.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "PostBindTaskDocuments" ADD CONSTRAINT "TestBlockDocument"
            CHECK (octet_length("Content") = 0) NOT VALID
            """);
        try
        {
            Assert.True(task.CompleteDocumentation("wording.pdf", policy.IssuedAt.AddDays(1)));
            writer.PostBindTaskDocuments.Add(new PostBindTaskDocument(task.Id, [1]));
            var failure = await Assert.ThrowsAsync<DbUpdateException>(() => writer.SaveChangesAsync());
            var postgres = Assert.IsType<PostgresException>(failure.InnerException);
            Assert.Equal("TestBlockDocument", postgres.ConstraintName);

            await using var reader = database.CreateContext();
            var storedTask = await reader.PostBindTasks.SingleAsync(row => row.Id == task.Id);
            Assert.Null(storedTask.CompletedAt);
            Assert.Null(storedTask.DocumentFileName);
            Assert.False(await reader.PostBindTaskDocuments.AnyAsync(row => row.TaskId == task.Id));
        }
        finally
        {
            await writer.Database.ExecuteSqlRawAsync("""
                ALTER TABLE "PostBindTaskDocuments" DROP CONSTRAINT "TestBlockDocument"
                """);
        }
    }

    [Fact]
    public async Task AllowsDistinctReminderDaysAndTasksButRejectsTheSameTaskDayTwice()
    {
        await using var context = database.CreateContext();
        var policy = await CreatePolicyWithTasksAsync(context);
        var tasks = await context.PostBindTasks.Where(task => task.PolicyId == policy.Id).ToListAsync();
        var documentation = tasks.Single(task => task.Type == PostBindTaskType.UploadDocumentation);
        var rationale = tasks.Single(task => task.Type == PostBindTaskType.UnderwritingRationale);
        var createdAt = new DateTimeOffset(2027, 1, 12, 10, 0, 0, TimeSpan.FromHours(2));

        context.PostBindReminders.AddRange(
            new PostBindReminder(documentation.Id, PostBindReminder.FirstReminderDay, createdAt.AddDays(-7)),
            new PostBindReminder(documentation.Id, PostBindReminder.DueDateReminderDay, createdAt),
            new PostBindReminder(rationale.Id, PostBindReminder.FirstReminderDay, createdAt.AddDays(-7)));
        await context.SaveChangesAsync();

        var stored = await context.PostBindReminders.AsNoTracking()
            .Where(reminder => reminder.PostBindTaskId == documentation.Id)
            .OrderBy(reminder => reminder.ReminderDay).ToListAsync();
        Assert.Equal(new[] { 14, 21 }, stored.Select(reminder => reminder.ReminderDay));
        Assert.Equal(createdAt.ToUniversalTime(), stored[1].CreatedAt);
        Assert.Equal(TimeSpan.Zero, stored[1].CreatedAt.Offset);
        Assert.True(await context.PostBindReminders.AnyAsync(reminder => reminder.PostBindTaskId == rationale.Id));

        context.PostBindReminders.Add(new PostBindReminder(documentation.Id, 14, createdAt));
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("IX_PostBindReminders_PostBindTaskId_ReminderDay", postgres.ConstraintName);
    }

    [Fact]
    public async Task DatabaseRejectsAnUnsupportedReminderDay()
    {
        await using var context = database.CreateContext();
        var policy = await CreatePolicyWithTasksAsync(context);
        var taskId = await context.PostBindTasks.Where(task => task.PolicyId == policy.Id)
            .Select(task => task.Id).FirstAsync();
        var createdAt = policy.IssuedAt.AddDays(15);

        var failure = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PostBindReminders" ("PostBindTaskId", "ReminderDay", "CreatedAt")
            VALUES ({taskId}, {15}, {createdAt})
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
        Assert.Equal("CK_PostBindReminders_ReminderDay", failure.ConstraintName);
    }

    [Fact]
    public async Task CatchesUpOnMissedDaysWithoutDuplicatingRemindersOrRemindingCompletedTasks()
    {
        await using var context = database.CreateContext();
        var policy = await CreatePolicyWithTasksAsync(context);
        var tasks = await context.PostBindTasks.Where(task => task.PolicyId == policy.Id).ToListAsync();
        var documentation = tasks.Single(task => task.Type == PostBindTaskType.UploadDocumentation);
        var rationale = tasks.Single(task => task.Type == PostBindTaskType.UnderwritingRationale);
        var taskIds = tasks.Select(task => task.Id).ToArray();
        var store = new EfPostBindReminderStore(context);

        await store.CreateDueAsync(policy.IssuedAt.AddDays(13), CancellationToken.None);
        Assert.Empty(await ReadRemindersAsync());

        var day15 = policy.IssuedAt.AddDays(15);
        await using (var concurrentContext = database.CreateContext())
        {
            await Task.WhenAll(
                store.CreateDueAsync(day15, CancellationToken.None),
                new EfPostBindReminderStore(concurrentContext).CreateDueAsync(day15, CancellationToken.None));
        }

        var caughtUp = await ReadRemindersAsync();
        Assert.Equal(2, caughtUp.Count);
        Assert.All(caughtUp, reminder =>
        {
            Assert.Equal(14, reminder.ReminderDay);
            Assert.Equal(day15, reminder.CreatedAt);
        });

        rationale.CompleteRationale("Zadatak završen prije drugog podsjetnika.", day15.AddDays(2));
        await context.SaveChangesAsync();

        var day21AtEight = policy.IssuedAt.AddDays(21).AddHours(-2);
        await store.CreateDueAsync(day21AtEight, CancellationToken.None);
        Assert.Equal(0, await store.CreateDueAsync(day21AtEight, CancellationToken.None));

        var reminders = await ReadRemindersAsync();
        Assert.Equal(new[] { 14, 21 }, reminders.Where(row => row.PostBindTaskId == documentation.Id)
            .Select(row => row.ReminderDay).Order());
        Assert.Equal(14, Assert.Single(reminders, row => row.PostBindTaskId == rationale.Id).ReminderDay);

        var policyWithBothRemindersMissed = await CreatePolicyWithTasksAsync(context);
        var newTaskIds = await context.PostBindTasks.Where(task => task.PolicyId == policyWithBothRemindersMissed.Id)
            .Select(task => task.Id).ToListAsync();
        await store.CreateDueAsync(day21AtEight.AddDays(2), CancellationToken.None);
        var lateReminders = await context.PostBindReminders.AsNoTracking()
            .Where(reminder => newTaskIds.Contains(reminder.PostBindTaskId)).ToListAsync();
        Assert.Equal(4, lateReminders.Count);
        Assert.All(lateReminders.GroupBy(reminder => reminder.PostBindTaskId),
            group => Assert.Equal(new[] { 14, 21 }, group.Select(row => row.ReminderDay).Order()));

        Task<List<PostBindReminder>> ReadRemindersAsync() =>
            context.PostBindReminders.AsNoTracking().Where(reminder => taskIds.Contains(reminder.PostBindTaskId))
                .ToListAsync();
    }

    private static async Task<Policy> CreatePolicyWithTasksAsync(UnderwritingDbContext context)
    {
        var issuedAt = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        var submission = new Submission(new Broker("Post-bind broker"), new Insured("Post-bind insured"),
            "Cyber", 200_000m, new DateOnly(2027, 1, 1));
        context.Submissions.Add(submission);
        await context.SaveChangesAsync();

        var quote = new Quote(submission.Id, 30_000m, 200_000m, 500m);
        context.Quotes.Add(quote);
        await context.SaveChangesAsync();

        var request = new BindRequest(quote.Options[0].Id, issuedAt);
        request.StartChecking();
        request.Complete(issuedAt, []);
        context.BindRequests.Add(request);
        await context.SaveChangesAsync();

        var policy = new Policy(request.Id, issuedAt);
        context.Policies.Add(policy);
        await context.SaveChangesAsync();

        context.PostBindTasks.AddRange(PostBindTask.CreateForIssuedPolicy(policy.Id, policy.IssuedAt,
            quote.Options[0].Premium, rationalePremiumThreshold: 25_000m));
        await context.SaveChangesAsync();
        return policy;
    }
}
