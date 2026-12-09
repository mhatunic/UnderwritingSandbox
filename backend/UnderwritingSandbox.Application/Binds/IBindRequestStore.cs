using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Application.Binds;

public interface IBindRequestStore
{
    Task AddAsync(BindRequest request, CancellationToken cancellationToken);
    Task<BindRequest?> FindAsync(int requestId, CancellationToken cancellationToken);
    Task<BindRequest?> FindForUpdateAsync(int requestId, CancellationToken cancellationToken);
    Task<bool> HasProcessedMessageAsync(string messageId, CancellationToken cancellationToken);
    Task<bool> TrySaveOutcomeAsync(BindRequest request, string messageId, Policy? policy,
        CancellationToken cancellationToken);
}
