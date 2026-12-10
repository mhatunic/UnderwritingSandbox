using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Binds;

public sealed class EfBindRequestStore(UnderwritingDbContext context) : IBindRequestStore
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

    public async Task<bool> TrySaveOutcomeAsync(BindRequest request, string messageId, Policy? policy,
        CancellationToken cancellationToken)
    {
        var completedAt = request.CompletedAt ?? throw new InvalidOperationException("The Bind request must be completed.");
        context.InboxMessages.Add(new InboxMessage(messageId, request.Id, completedAt));
        if (policy is not null)
            context.Policies.Add(policy);

        try
        {
            // EF saves the tracked Bind request, inbox entry and optional policy atomically.
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException ||
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "PK_InboxMessages" or "IX_Policies_BindRequestId"
            })
        {
            // Query PostgreSQL after rollback, rather than trusting the failed scope's tracked state.
            var alreadyCompleted = await context.BindRequests.AnyAsync(stored => stored.Id == request.Id &&
                (stored.Status == BindRequestStatus.Bound || stored.Status == BindRequestStatus.Rejected), cancellationToken);
            if (alreadyCompleted)
                return false;

            throw;
        }
    }
}
