using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Pagination;
using UnderwritingSandbox.Application.Policies;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.PostBind;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Pagination;
using UnderwritingSandbox.Infrastructure.Persistence;
using UnderwritingSandbox.Infrastructure.PostBind;

namespace UnderwritingSandbox.Infrastructure.Policies;

public sealed class EfPolicyFileStore(UnderwritingDbContext context, TimeProvider timeProvider) : IPolicyFileStore
{
    public Task<PolicyFileDetails?> GetAsync(int policyId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return (from policy in context.Policies.AsNoTracking()
            join request in context.BindRequests on policy.BindRequestId equals request.Id
            join option in context.Set<QuoteOption>() on request.QuoteOptionId equals option.Id
            join quote in context.Quotes on option.QuoteId equals quote.Id
            where policy.Id == policyId
            select new PolicyFileDetails(policy.Id, policy.IssuedAt, policy.FileClosedAt,
                quote.SubmissionId, quote.Id, option.Id,
                context.PostBindTasks.Where(task => task.PolicyId == policy.Id)
                    .OrderBy(task => task.Id)
                    .Select(task => new PolicyFileTask(task.Id, task.Type.ToString(), task.DueAt,
                        task.CompletedAt == null ? "Open" : "Completed",
                        task.CompletedAt == null && task.DueAt < now, task.CompletedAt, task.Rationale,
                        task.DocumentFileName, context.PostBindReminders
                            .Where(reminder => reminder.PostBindTaskId == task.Id)
                            .OrderBy(reminder => reminder.ReminderDay)
                            .Select(reminder => new PolicyTaskReminder(reminder.ReminderDay, reminder.CreatedAt))
                            .ToList()))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OverduePostBindTask>> GetOverdueTasksAsync(CancellationToken cancellationToken) =>
        await ReadOverdueTasks(timeProvider.GetUtcNow()).ToListAsync(cancellationToken);

    public Task<PageResult<OverduePostBindTask>> GetOverdueTasksPageAsync(PageRequest page,
        CancellationToken cancellationToken) =>
        ReadOverdueTasks(timeProvider.GetUtcNow()).ReadPageAsync(page, cancellationToken);

    private IQueryable<OverduePostBindTask> ReadOverdueTasks(DateTimeOffset now) =>
        context.PostBindTasks.AsNoTracking()
            .Where(task => task.CompletedAt == null && task.DueAt < now)
            .OrderBy(task => task.DueAt)
            .ThenBy(task => task.Id)
            .Select(task => new OverduePostBindTask(task.Id, task.PolicyId, task.Type.ToString(), task.DueAt));

    public Task<TaskCompletionOutcome> CompleteRationaleAsync(int policyId, int taskId, string rationale,
        CancellationToken cancellationToken) =>
        CompleteTaskAsync(policyId, taskId, PostBindTaskType.UnderwritingRationale,
            (task, completedAt) => task.CompleteRationale(rationale, completedAt), cancellationToken);

    public Task<TaskCompletionOutcome> CompleteDocumentationAsync(int policyId, int taskId, string fileName,
        byte[] content, CancellationToken cancellationToken) =>
        CompleteTaskAsync(policyId, taskId, PostBindTaskType.UploadDocumentation,
            (task, completedAt) =>
            {
                if (task.CompleteDocumentation(fileName, completedAt))
                    context.PostBindTaskDocuments.Add(new PostBindTaskDocument(task.Id, content));
            }, cancellationToken);

    public async Task<PolicyFileClosureResult?> CloseAsync(int policyId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var policy = await FindPolicyForUpdateAsync(policyId, cancellationToken);
        if (policy is null)
            return null;

        var tasks = await context.PostBindTasks.Where(task => task.PolicyId == policy.Id)
            .OrderBy(task => task.Id).ToListAsync(cancellationToken);
        var result = policy.CloseFile(tasks, GetPersistedUtcNow());
        if (result is PolicyFileClosureResult.Closed)
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }

    private async Task<TaskCompletionOutcome> CompleteTaskAsync(int policyId, int taskId, PostBindTaskType expectedType,
        Action<PostBindTask, DateTimeOffset> complete, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (await FindPolicyForUpdateAsync(policyId, cancellationToken) is null)
            return TaskCompletionOutcome.NotFound;

        var task = await context.PostBindTasks.SingleOrDefaultAsync(
            task => task.PolicyId == policyId && task.Id == taskId, cancellationToken);
        if (task is null)
            return TaskCompletionOutcome.NotFound;
        if (task.Type != expectedType)
            return TaskCompletionOutcome.WrongTaskType;

        complete(task, GetPersistedUtcNow());
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TaskCompletionOutcome.Completed;
    }

    private async Task<Policy?> FindPolicyForUpdateAsync(int policyId, CancellationToken cancellationToken)
    {
        var policies = await context.Policies.FromSql($"""
            SELECT * FROM "Policies" WHERE "Id" = {policyId} FOR UPDATE
            """).AsTracking().ToListAsync(cancellationToken);
        return policies.SingleOrDefault();
    }

    private DateTimeOffset GetPersistedUtcNow()
    {
        var ticks = timeProvider.GetUtcNow().UtcTicks;
        return new DateTimeOffset(ticks - ticks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
    }
}
