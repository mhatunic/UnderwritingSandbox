using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Messaging;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes.CreateQuote;

public sealed class CreateQuoteHandler(
    ISubmissionRepository submissions,
    IQuoteRepository quotes,
    ControlsEngine controls,
    QuoteCreatedPublisher events) : IRequestHandler<CreateQuoteCommand, CreateQuoteResult>
{
    public async Task<CreateQuoteResult> HandleAsync(CreateQuoteCommand request, CancellationToken cancellationToken)
    {
        var submission = await submissions.FindAsync(request.SubmissionId);
        if (submission is null)
            return new CreateQuoteResult.SubmissionNotFound();

        var report = await controls.EvaluateAsync(
            new ControlContext(submission, request.BrokerRegion, ControlStage.Quote), cancellationToken);
        if (report.OverallStatus == ControlStatus.Failed)
            return new CreateQuoteResult.BlockedByControls();

        var quote = new Quote(submission.Id, request.Premium!.Value, request.Limit!.Value, request.Deductible!.Value,
            request.IsRenewal, request.ExpiringPremium);
        await quotes.AddAsync(quote, cancellationToken);

        await events.PublishAsync(new QuoteCreated(quote.Id, quote.SubmissionId), cancellationToken);
        return new CreateQuoteResult.Created(quote);
    }
}
