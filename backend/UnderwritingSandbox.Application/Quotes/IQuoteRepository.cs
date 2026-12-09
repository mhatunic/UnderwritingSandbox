using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public interface IQuoteRepository
{
    Task AddAsync(Quote quote, CancellationToken cancellationToken);
    Task<Quote?> FindAsync(int submissionId, int quoteId, CancellationToken cancellationToken);
    Task<Quote?> FindByOptionAsync(int optionId, CancellationToken cancellationToken);
    Task<Quote?> FindForUpdateAsync(int submissionId, int quoteId, CancellationToken cancellationToken);
    Task SaveAddedOptionAsync(CancellationToken cancellationToken);
    Task<bool> TrySaveRateChangeOverrideAsync(CancellationToken cancellationToken);
}
