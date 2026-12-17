using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public abstract record AddQuoteOptionResult
{
    public sealed record Added(QuoteOption Option) : AddQuoteOptionResult;
    public sealed record Invalid(Dictionary<string, string[]> Errors) : AddQuoteOptionResult;
    public sealed record NotFound : AddQuoteOptionResult;
    public sealed record BlockedByControls(ControlsReport Report) : AddQuoteOptionResult;
}

public sealed class AddQuoteOptionHandler(ISubmissionRepository submissions, IQuoteRepository quotes,
    ControlsEngine controls, QuoteEventPublisher events, IUnderwriterAuthorityProvider authority, TimeProvider timeProvider)
{
    public async Task<AddQuoteOptionResult> HandleAsync(int submissionId, int quoteId,
        decimal? premium, decimal? limit, decimal? deductible, string brokerRegion,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        QuoteOptionValidation.Validate(errors, premium, limit, deductible);
        if (errors.Count > 0)
            return new AddQuoteOptionResult.Invalid(errors);

        var quote = await quotes.FindForUpdateAsync(submissionId, quoteId, cancellationToken);
        if (quote is null)
            return new AddQuoteOptionResult.NotFound();

        var submission = await submissions.FindAsync(submissionId);
        if (submission is null)
            return new AddQuoteOptionResult.NotFound();

        var context = new ControlContext(submission, brokerRegion, ControlStage.Quote, ProposedOptionLimit: limit);
        var report = await controls.EvaluateAsync(context, cancellationToken);
        var actorId = authority.GetUnderwriter() is { } underwriter ? $"demo:underwriter:{underwriter.Id}" : "system:quote-api";
        var evaluation = ControlsEvaluatedEvent.Create(context, report, actorId, timeProvider.GetUtcNow());
        evaluation = evaluation with { Payload = evaluation.Payload with { QuoteId = quote.Id } };
        if (report.OverallStatus == ControlStatus.Failed)
        {
            await quotes.SaveControlsEvaluationAsync(evaluation, cancellationToken);
            return new AddQuoteOptionResult.BlockedByControls(report);
        }

        var option = quote.AddOption(premium!.Value, limit!.Value, deductible!.Value);
        await quotes.SaveAddedOptionAsync(option, evaluation, cancellationToken);

        await events.PublishAsync(new QuoteUpdated(quote.Id, quote.SubmissionId), CancellationToken.None);
        return new AddQuoteOptionResult.Added(option);
    }
}
