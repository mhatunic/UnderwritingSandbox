using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class BindOutboxDispatch(UnderwritingDbContext context, RabbitMqBindRequestedPublisher publisher)
{
    public async Task<bool> TryDispatchNextAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var pending = await context.OutboxMessages.FromSqlRaw("""
            SELECT "MessageId", "BindRequestId", "Payload", "CreatedAt", "PublishedAt", "TraceParent", "TraceState"
            FROM "OutboxMessages"
            WHERE "PublishedAt" IS NULL
            ORDER BY "CreatedAt", "MessageId"
            LIMIT 1
            FOR UPDATE SKIP LOCKED
            """).AsTracking().ToListAsync(cancellationToken);

        var message = pending.SingleOrDefault();
        if (message is null || !await publisher.TryPublishAsync(message, cancellationToken))
            return false;

        message.MarkPublished(DateTimeOffset.UtcNow);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
