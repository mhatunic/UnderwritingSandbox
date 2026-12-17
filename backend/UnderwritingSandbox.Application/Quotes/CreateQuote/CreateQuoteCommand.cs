using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes.CreateQuote;

public sealed record CreateQuoteCommand(
    int SubmissionId, decimal? Premium, decimal? Limit, decimal? Deductible, string BrokerRegion,
    bool IsRenewal = false, decimal? ExpiringPremium = null);

public abstract record CreateQuoteResult
{
    public sealed record Created(Quote Quote) : CreateQuoteResult;
    public sealed record SubmissionNotFound : CreateQuoteResult;
    public sealed record BlockedByControls(ControlsReport Report) : CreateQuoteResult;
    public sealed record Invalid(Dictionary<string, string[]> Errors) : CreateQuoteResult;
}
