using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Application.Binds;

public abstract record RequestBindResult
{
    public sealed record NotFound : RequestBindResult;
    public sealed record Accepted(BindRequest Request) : RequestBindResult;
    public sealed record PublishUnconfirmed(BindRequest Request) : RequestBindResult;
}

public sealed class RequestBindHandler(IQuoteRepository quotes, IBindRequestStore requests,
    IBindRequestedPublisher publisher, TimeProvider timeProvider)
{
    public async Task<RequestBindResult> HandleAsync(int submissionId, int quoteId, int optionId,
        CancellationToken cancellationToken)
    {
        var quote = await quotes.FindAsync(submissionId, quoteId, cancellationToken);
        if (quote is null || !quote.Options.Any(option => option.Id == optionId))
            return new RequestBindResult.NotFound();

        var request = new BindRequest(optionId, timeProvider.GetUtcNow());
        await requests.AddAsync(request, cancellationToken);

        // Once PostgreSQL has committed, let the bounded publish finish even if the HTTP client disconnects.
        var published = await publisher.TryPublishAsync(new BindRequested(request.Id), CancellationToken.None);
        return published
            ? new RequestBindResult.Accepted(request)
            : new RequestBindResult.PublishUnconfirmed(request);
    }
}
