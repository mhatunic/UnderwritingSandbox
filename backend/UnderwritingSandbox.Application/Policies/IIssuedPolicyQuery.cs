using UnderwritingSandbox.Application.Pagination;

namespace UnderwritingSandbox.Application.Policies;

public sealed record IssuedPolicy(
    int PolicyId,
    string InsuredName,
    string BrokerName,
    DateTimeOffset IssuedAt,
    decimal BoundLimit,
    int SubmissionId,
    int QuoteId,
    int QuoteOptionId,
    IReadOnlyList<IssuedPolicyTask> PostBindTasks)
{
    public DateTimeOffset? FileClosedAt { get; init; }
}

public sealed record IssuedPolicyTask(int Id, string Type, DateTimeOffset DueAt, string Status);

public interface IIssuedPolicyQuery
{
    Task<IReadOnlyList<IssuedPolicy>> GetAsync(CancellationToken cancellationToken);

    Task<PageResult<IssuedPolicy>> GetPageAsync(PageRequest page, CancellationToken cancellationToken);
}
