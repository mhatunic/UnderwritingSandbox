using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed class EfQuoteProjectionSource(UnderwritingDbContext context)
{
    public Task<QuoteReadDocument?> FindAsync(int quoteId, int submissionId, CancellationToken cancellationToken) =>
        Documents(context.Quotes.Where(quote => quote.Id == quoteId && quote.SubmissionId == submissionId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<QuoteReadDocument>> ReadBatchAsync(int afterId, int take,
        CancellationToken cancellationToken) =>
        await Documents(context.Quotes.Where(quote => quote.Id > afterId).OrderBy(quote => quote.Id).Take(take))
            .ToListAsync(cancellationToken);

    private IQueryable<QuoteReadDocument> Documents(IQueryable<Quote> quotes) =>
        from quote in quotes.AsNoTracking()
        join submission in context.Submissions on quote.SubmissionId equals submission.Id
        select new QuoteReadDocument(
            quote.Id, quote.SubmissionId, submission.BrokerId, submission.Broker.Name, submission.Insured.Name,
            quote.TechnicalPrice, quote.BenchmarkPrice, quote.IsRenewal, quote.ExpiringPremium, quote.RateChangePercent,
            quote.RateChangeOverridePercent, quote.RateChangeOverrideComment,
            quote.Options.OrderBy(option => option.Id)
                .Select(option => new QuoteOptionReadDocument(option.Id, option.Premium, option.Limit, option.Deductible))
                .ToArray());
}
