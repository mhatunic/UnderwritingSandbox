using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class UnderwritingOutboxDispatch(UnderwritingDbContext context, UnderwritingKafkaPublisher publisher,
    TimeProvider timeProvider)
{
    public async Task<bool> TryDispatchNextAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // A later event can claim the same key only after the earlier event is published.
        var pending = await context.UnderwritingOutboxMessages.FromSqlRaw("""
            SELECT candidate.*
            FROM "UnderwritingOutboxMessages" AS candidate
            WHERE candidate."PublishedAt" IS NULL
              AND NOT EXISTS (
                  SELECT 1
                  FROM "UnderwritingOutboxMessages" AS earlier
                  WHERE earlier."PartitionKey" = candidate."PartitionKey"
                    AND earlier."Id" < candidate."Id"
                    AND earlier."PublishedAt" IS NULL
              )
            ORDER BY candidate."Id"
            LIMIT 1
            FOR UPDATE OF candidate SKIP LOCKED
            """).AsTracking().ToListAsync(cancellationToken);

        var message = pending.SingleOrDefault();
        if (message is null)
            return false;

        await publisher.PublishAsync(message, cancellationToken);
        message.MarkPublished(timeProvider.GetUtcNow());
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
