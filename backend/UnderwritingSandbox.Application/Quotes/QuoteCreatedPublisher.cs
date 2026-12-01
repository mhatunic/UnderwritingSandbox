using Microsoft.Extensions.Logging;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public interface IQuoteCreatedHandler
{
    Task HandleAsync(QuoteCreated quoteCreated, CancellationToken cancellationToken);
}

public sealed class QuoteCreatedPublisher(
    IEnumerable<IQuoteCreatedHandler> handlers,
    ILogger<QuoteCreatedPublisher> logger)
{
    public async Task PublishAsync(QuoteCreated quoteCreated, CancellationToken cancellationToken)
    {
        logger.LogInformation("Raised QuoteCreated for quote {QuoteId} on submission {SubmissionId}.",
            quoteCreated.QuoteId, quoteCreated.SubmissionId);

        foreach (var handler in handlers)
            await handler.HandleAsync(quoteCreated, cancellationToken);
    }
}
