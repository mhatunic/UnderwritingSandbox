using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Pagination;
using UnderwritingSandbox.Application.Policies;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Pagination;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Policies;

public sealed class EfIssuedPolicyQuery(UnderwritingDbContext context) : IIssuedPolicyQuery
{
    public async Task<IReadOnlyList<IssuedPolicy>> GetAsync(CancellationToken cancellationToken) =>
        await ReadIssuedPolicies().ToListAsync(cancellationToken);

    public Task<PageResult<IssuedPolicy>> GetPageAsync(PageRequest page, CancellationToken cancellationToken) =>
        ReadIssuedPolicies().ReadPageAsync(page, cancellationToken);

    private IQueryable<IssuedPolicy> ReadIssuedPolicies() =>
        from policy in context.Policies.AsNoTracking()
        join request in context.BindRequests on policy.BindRequestId equals request.Id
        join option in context.Set<QuoteOption>() on request.QuoteOptionId equals option.Id
        join quote in context.Quotes on option.QuoteId equals quote.Id
        join submission in context.Submissions on quote.SubmissionId equals submission.Id
        where request.Status == BindRequestStatus.Bound
        orderby policy.IssuedAt descending, policy.Id descending
        select new IssuedPolicy(policy.Id, submission.Insured.Name, submission.Broker.Name, policy.IssuedAt,
            option.Limit, submission.Id, quote.Id, option.Id,
            context.PostBindTasks
                .Where(task => task.PolicyId == policy.Id)
                .OrderBy(task => task.Id)
                .Select(task => new IssuedPolicyTask(task.Id, task.Type.ToString(), task.DueAt,
                    task.CompletedAt == null ? "Open" : "Completed"))
                .ToList())
        {
            FileClosedAt = policy.FileClosedAt
        };
}
