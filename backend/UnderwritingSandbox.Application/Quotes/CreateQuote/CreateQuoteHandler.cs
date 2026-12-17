using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Application.Messaging;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes.CreateQuote;

public sealed class CreateQuoteHandler(
    ISubmissionRepository submissions,
    IQuoteRepository quotes,
    ControlsEngine controls,
    QuoteEventPublisher events,
    IUnderwriterAuthorityProvider authority,
    TimeProvider timeProvider) : IRequestHandler<CreateQuoteCommand, CreateQuoteResult>
{
    public async Task<CreateQuoteResult> HandleAsync(CreateQuoteCommand request, CancellationToken cancellationToken)
    {
        var submission = await submissions.FindAsync(request.SubmissionId);
        if (submission is null)
            return new CreateQuoteResult.SubmissionNotFound();

        var context = new ControlContext(submission, request.BrokerRegion, ControlStage.Quote,
            ProposedOptionLimit: request.Limit);
        var report = await controls.EvaluateAsync(context, cancellationToken);
        var actorId = authority.GetUnderwriter() is { } underwriter ? $"demo:underwriter:{underwriter.Id}" : "system:quote-api";
        var evaluation = ControlsEvaluatedEvent.Create(context, report, actorId, timeProvider.GetUtcNow());
        if (report.OverallStatus == ControlStatus.Failed)
        {
            await quotes.SaveControlsEvaluationAsync(evaluation, cancellationToken);
            return new CreateQuoteResult.BlockedByControls(report);
        }

        var quote = new Quote(submission.Id, request.Premium!.Value, request.Limit!.Value, request.Deductible!.Value,
            request.IsRenewal, request.ExpiringPremium);
        await quotes.AddWithControlsAsync(quote, evaluation, cancellationToken);

        await events.PublishAsync(new QuoteCreated(quote.Id, quote.SubmissionId), cancellationToken);
        return new CreateQuoteResult.Created(quote);
    }
}
