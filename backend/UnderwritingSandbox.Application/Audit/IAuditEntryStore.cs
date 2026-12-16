using System.Text.Json;
using UnderwritingSandbox.Application.Events;

namespace UnderwritingSandbox.Application.Audit;

public interface IAuditEntryStore
{
    // Returns false when this event has already been recorded.
    Task<bool> TryAppendAsync(UnderwritingEvent<JsonElement> @event, CancellationToken cancellationToken);
}
