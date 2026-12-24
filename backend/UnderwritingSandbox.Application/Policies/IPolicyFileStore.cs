using UnderwritingSandbox.Application.Pagination;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Application.Policies;

public interface IPolicyFileStore
{
    Task<PolicyFileDetails?> GetAsync(int policyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OverduePostBindTask>> GetOverdueTasksAsync(CancellationToken cancellationToken);

    Task<PageResult<OverduePostBindTask>> GetOverdueTasksPageAsync(PageRequest page, CancellationToken cancellationToken);

    Task<TaskCompletionOutcome> CompleteRationaleAsync(int policyId, int taskId, string rationale,
        CancellationToken cancellationToken);

    Task<TaskCompletionOutcome> CompleteDocumentationAsync(int policyId, int taskId, string fileName,
        byte[] content, CancellationToken cancellationToken);

    Task<PolicyFileClosureResult?> CloseAsync(int policyId, CancellationToken cancellationToken);
}

public sealed record PolicyFileDetails(int PolicyId, DateTimeOffset IssuedAt, DateTimeOffset? FileClosedAt,
    int SubmissionId, int QuoteId, int QuoteOptionId, IReadOnlyList<PolicyFileTask> PostBindTasks);

public sealed record PolicyFileTask(int Id, string Type, DateTimeOffset DueAt, string Status, bool IsOverdue,
    DateTimeOffset? CompletedAt, string? Rationale, string? DocumentFileName,
    IReadOnlyList<PolicyTaskReminder> Reminders);

public sealed record PolicyTaskReminder(int ReminderDay, DateTimeOffset CreatedAt);

public sealed record OverduePostBindTask(int TaskId, int PolicyId, string Type, DateTimeOffset DueAt);

public enum TaskCompletionOutcome
{
    Completed,
    NotFound,
    WrongTaskType
}
