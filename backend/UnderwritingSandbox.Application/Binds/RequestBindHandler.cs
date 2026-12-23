using Microsoft.Extensions.Logging;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Application.Binds;

public abstract record RequestBindResult
{
    public sealed record NotFound : RequestBindResult;
    public sealed record Accepted(BindRequest Request) : RequestBindResult;
}

public sealed class RequestBindHandler(IQuoteRepository quotes, IBindRequestStore requests, TimeProvider timeProvider,
    ILogger<RequestBindHandler> logger)
{
    public async Task<RequestBindResult> HandleAsync(int submissionId, int quoteId, int optionId,
        CancellationToken cancellationToken)
    {
        var quote = await quotes.FindAsync(submissionId, quoteId, cancellationToken);
        if (quote is null || !quote.Options.Any(option => option.Id == optionId))
            return new RequestBindResult.NotFound();

        var request = new BindRequest(optionId, timeProvider.GetUtcNow());
        await requests.AddWithOutboxAsync(request, cancellationToken);
        logger.LogInformation("Accepted Bind request {BindRequestId} for quote option {QuoteOptionId}.",
            request.Id, optionId);
        return new RequestBindResult.Accepted(request);
    }
}
