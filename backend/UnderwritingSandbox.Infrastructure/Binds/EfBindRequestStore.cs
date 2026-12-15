using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Binds;

public sealed class EfBindRequestStore(UnderwritingDbContext context, TimeProvider timeProvider,
    IOptions<BindProcessingOptions> options) : IBindRequestStore
{
    public async Task AddWithOutboxAsync(BindRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        context.BindRequests.Add(request);
        // The first save populates the database-generated ID needed by BindRequested.
        await context.SaveChangesAsync(cancellationToken);

        var message = new BindRequested(request.Id);
        var payload = JsonSerializer.Serialize(message, JsonSerializerOptions.Web);
        context.OutboxMessages.Add(new BindOutboxMessage(message.GetMessageId(), request.Id, payload, request.RequestedAt));
        await context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken); 
    }

    public Task<BindRequest?> FindAsync(int requestId, CancellationToken cancellationToken) =>
        context.BindRequests.AsNoTracking()
            .SingleOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public Task<BindRequest?> FindLatestForOptionAsync(int optionId, CancellationToken cancellationToken) =>
        context.BindRequests.AsNoTracking()
            .Where(request => request.QuoteOptionId == optionId)
            .OrderByDescending(request => request.RequestedAt)
            .ThenByDescending(request => request.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<BindRequest?> FindForUpdateAsync(int requestId, CancellationToken cancellationToken) =>
        context.BindRequests.AsTracking()
            .SingleOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public Task<bool> HasProcessedMessageAsync(string messageId, CancellationToken cancellationToken) =>
        context.InboxMessages.AnyAsync(message => message.MessageId == messageId, cancellationToken);

    public async Task<bool> TrySaveCheckingAsync(BindRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // A concurrent delivery may have entered Checking or already finished processing.
            var entry = context.Entry(request);
            await entry.ReloadAsync(cancellationToken);
            return entry.State != EntityState.Detached && request.Status == BindRequestStatus.Checking;
        }
    }

    public async Task<bool> TryRejectExpiredAsync(int requestId, CancellationToken cancellationToken) =>
        await RejectExpiredAsync(context.BindRequests.Where(request => request.Id == requestId), cancellationToken) > 0;

    public Task<int> RejectExpiredAsync(CancellationToken cancellationToken) =>
        RejectExpiredAsync(context.BindRequests, cancellationToken);

    private Task<int> RejectExpiredAsync(IQueryable<BindRequest> requests, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var cutoff = now - options.Value.Timeout;

        return requests
            .Where(request => (request.Status == BindRequestStatus.Requested || request.Status == BindRequestStatus.Checking)
                && request.RequestedAt <= cutoff)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(request => request.Status, BindRequestStatus.Rejected)
                .SetProperty(request => request.CompletedAt, now)
                .SetProperty(request => request.RejectionReasons, new[] { BindRequest.TimeoutReason }), cancellationToken);
    }

    public async Task<bool> TrySaveOutcomeAsync(BindRequest request, string messageId,
        IReadOnlyList<string> rejectionReasons, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // Read the current database status under a row lock before deciding whether to issue a policy.
        var statuses = await context.Database.SqlQuery<string>($"""
            SELECT "Status" AS "Value"
            FROM "BindRequests"
            WHERE "Id" = {request.Id}
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        if (statuses.SingleOrDefault() != nameof(BindRequestStatus.Checking))
            return false;

        var completedAt = timeProvider.GetUtcNow();
        if (request.RequestedAt <= completedAt - options.Value.Timeout)
            request.RejectAsTimedOut(completedAt);
        else
            request.Complete(completedAt, rejectionReasons);

        context.InboxMessages.Add(new InboxMessage(messageId, request.Id, completedAt));
        if (request.Status == BindRequestStatus.Bound)
            context.Policies.Add(new Policy(request.Id, completedAt));

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
