using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public abstract record OverrideQuoteRateChangeResult
{
    public sealed record Saved(Quote Quote) : OverrideQuoteRateChangeResult;
    public sealed record Invalid(Dictionary<string, string[]> Errors) : OverrideQuoteRateChangeResult;
    public sealed record NotFound : OverrideQuoteRateChangeResult;
    public sealed record NotApplicable : OverrideQuoteRateChangeResult;
    public sealed record Conflict : OverrideQuoteRateChangeResult;
}

public sealed class OverrideQuoteRateChangeHandler(IQuoteRepository quotes, QuoteEventPublisher events)
{
    public async Task<OverrideQuoteRateChangeResult> HandleAsync(int submissionId, int quoteId,
        decimal? overridePercent, string? comment, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (overridePercent is null)
            errors["overridePercent"] = ["Unesi rate change override."];
        else if (!Quote.IsValidRateChangeOverride(overridePercent.Value))
            errors["overridePercent"] = ["Unesi procenat od najmanje -100, s do 20 cijelih cifara i dvije decimale."];

        var trimmedComment = comment?.Trim();
        if (string.IsNullOrEmpty(trimmedComment))
            errors["comment"] = ["Unesi razlog za rate change override."];
        else if (trimmedComment.Length > Quote.RateChangeOverrideCommentMaxLength)
            errors["comment"] = ["Komentar može imati najviše 500 znakova."];

        if (errors.Count > 0)
            return new OverrideQuoteRateChangeResult.Invalid(errors);

        var quote = await quotes.FindForUpdateAsync(submissionId, quoteId, cancellationToken);
        if (quote is null)
            return new OverrideQuoteRateChangeResult.NotFound();

        if (quote.IsRenewal != true || quote.RateChangePercent is null)
            return new OverrideQuoteRateChangeResult.NotApplicable();

        quote.OverrideRateChange(overridePercent!.Value, trimmedComment!);
        if (!await quotes.TrySaveRateChangeOverrideAsync(cancellationToken))
            return new OverrideQuoteRateChangeResult.Conflict();

        await events.PublishAsync(new QuoteUpdated(quote.Id, quote.SubmissionId), cancellationToken);
        return new OverrideQuoteRateChangeResult.Saved(quote);
    }
}
