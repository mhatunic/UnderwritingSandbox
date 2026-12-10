using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Application.Binds;

public interface IBindRequestStore
{
    Task AddWithOutboxAsync(BindRequest request, CancellationToken cancellationToken);
    Task<BindRequest?> FindAsync(int requestId, CancellationToken cancellationToken);
    Task<BindRequest?> FindLatestForOptionAsync(int optionId, CancellationToken cancellationToken);
    Task<BindRequest?> FindForUpdateAsync(int requestId, CancellationToken cancellationToken);
    Task<bool> HasProcessedMessageAsync(string messageId, CancellationToken cancellationToken);
    Task<bool> TrySaveCheckingAsync(BindRequest request, CancellationToken cancellationToken);
    Task<bool> TryRejectExpiredAsync(int requestId, CancellationToken cancellationToken);
    Task<int> RejectExpiredAsync(CancellationToken cancellationToken);
    Task<bool> TrySaveOutcomeAsync(BindRequest request, string messageId, IReadOnlyList<string> rejectionReasons,
        CancellationToken cancellationToken);
}
