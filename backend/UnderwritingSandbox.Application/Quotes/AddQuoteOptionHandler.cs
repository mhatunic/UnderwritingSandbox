using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public abstract record AddQuoteOptionResult
{
    public sealed record Added(QuoteOption Option) : AddQuoteOptionResult;
    public sealed record Invalid(Dictionary<string, string[]> Errors) : AddQuoteOptionResult;
    public sealed record NotFound : AddQuoteOptionResult;
    public sealed record BlockedByControls : AddQuoteOptionResult;
}

public sealed class AddQuoteOptionHandler(ISubmissionRepository submissions, IQuoteRepository quotes,
    ControlsEngine controls, QuoteEventPublisher events)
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

        var report = await controls.EvaluateAsync(
            new ControlContext(submission, brokerRegion, ControlStage.Quote), cancellationToken);
        if (report.OverallStatus == ControlStatus.Failed)
            return new AddQuoteOptionResult.BlockedByControls();

        var option = quote.AddOption(premium!.Value, limit!.Value, deductible!.Value);
        await quotes.SaveAddedOptionAsync(cancellationToken);

        await events.PublishAsync(new QuoteUpdated(quote.Id, quote.SubmissionId), CancellationToken.None);
        return new AddQuoteOptionResult.Added(option);
    }
}
