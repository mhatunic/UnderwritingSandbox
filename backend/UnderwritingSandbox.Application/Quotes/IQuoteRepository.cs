using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public interface IQuoteRepository
{
    Task AddWithControlsAsync(Quote quote, UnderwritingEvent<ControlsEvaluatedV1> evaluation, CancellationToken cancellationToken);
    Task<Quote?> FindAsync(int submissionId, int quoteId, CancellationToken cancellationToken);
    Task<Quote?> FindByOptionAsync(int optionId, CancellationToken cancellationToken);
    Task<Quote?> FindForUpdateAsync(int submissionId, int quoteId, CancellationToken cancellationToken);
    Task SaveAddedOptionAsync(QuoteOption option, UnderwritingEvent<ControlsEvaluatedV1> evaluation, CancellationToken cancellationToken);
    Task SaveControlsEvaluationAsync(UnderwritingEvent<ControlsEvaluatedV1> evaluation, CancellationToken cancellationToken);
    Task<bool> TrySaveRateChangeOverrideAsync(CancellationToken cancellationToken);
}
