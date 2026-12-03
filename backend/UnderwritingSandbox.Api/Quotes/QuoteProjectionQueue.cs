using System.Threading.Channels;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Api.Quotes;

internal sealed class QuoteProjectionQueue : IQuoteCreatedHandler, IQuoteUpdatedHandler
{
    private readonly Channel<(int QuoteId, int SubmissionId)> _queue =
        Channel.CreateUnbounded<(int, int)>(new UnboundedChannelOptions { SingleReader = true });

    public Task HandleAsync(QuoteCreated quoteCreated, CancellationToken cancellationToken) =>
        EnqueueAsync(quoteCreated.QuoteId, quoteCreated.SubmissionId);

    public Task HandleAsync(QuoteUpdated quoteUpdated, CancellationToken cancellationToken) =>
        EnqueueAsync(quoteUpdated.QuoteId, quoteUpdated.SubmissionId);

    public IAsyncEnumerable<(int QuoteId, int SubmissionId)> ReadAllAsync(CancellationToken cancellationToken) =>
        _queue.Reader.ReadAllAsync(cancellationToken);

    // The SQL write has committed, so the HTTP request cannot cancel the projection.
    private Task EnqueueAsync(int quoteId, int submissionId) =>
        _queue.Writer.WriteAsync((quoteId, submissionId)).AsTask();
}
