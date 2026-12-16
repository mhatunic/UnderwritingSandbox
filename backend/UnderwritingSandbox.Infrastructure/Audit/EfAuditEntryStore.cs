using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Audit;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Audit;

public sealed class EfAuditEntryStore(UnderwritingDbContext context) : IAuditEntryStore
{
    public async Task<bool> TryAppendAsync(UnderwritingEvent<JsonElement> @event, CancellationToken cancellationToken)
    {
        var occurredAt = @event.OccurredAt.ToUniversalTime();
        var payload = @event.Payload.GetRawText();
        var inserted = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AuditEntries" ("EventId", "SubmissionId", "EventType", "Version", "OccurredAt", "ActorId", "Payload")
            VALUES ({@event.EventId}, {@event.SubmissionId}, {@event.EventType}, {@event.Version}, {occurredAt},
                    {@event.ActorId}, CAST({payload} AS jsonb))
            ON CONFLICT ("EventId") DO NOTHING
            """, cancellationToken);

        return inserted == 1;
    }
}
