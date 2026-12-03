using Microsoft.Extensions.Logging;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public interface IQuoteCreatedHandler
{
    Task HandleAsync(QuoteCreated quoteCreated, CancellationToken cancellationToken);
}

public interface IQuoteUpdatedHandler
{
    Task HandleAsync(QuoteUpdated quoteUpdated, CancellationToken cancellationToken);
}

public sealed class QuoteEventPublisher(
    IEnumerable<IQuoteCreatedHandler> createdHandlers,
    IEnumerable<IQuoteUpdatedHandler> updatedHandlers,
    ILogger<QuoteEventPublisher> logger)
{
    public async Task PublishAsync(QuoteCreated quoteCreated, CancellationToken cancellationToken)
    {
        logger.LogInformation("Raised QuoteCreated for quote {QuoteId} on submission {SubmissionId}.",
            quoteCreated.QuoteId, quoteCreated.SubmissionId);

        foreach (var handler in createdHandlers)
            await handler.HandleAsync(quoteCreated, cancellationToken);
    }

    public async Task PublishAsync(QuoteUpdated quoteUpdated, CancellationToken cancellationToken)
    {
        logger.LogInformation("Raised QuoteUpdated for quote {QuoteId} on submission {SubmissionId}.",
            quoteUpdated.QuoteId, quoteUpdated.SubmissionId);

        foreach (var handler in updatedHandlers)
            await handler.HandleAsync(quoteUpdated, cancellationToken);
    }
}
