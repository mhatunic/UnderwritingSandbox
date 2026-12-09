using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed class EfQuoteRepository(UnderwritingDbContext context) : IQuoteRepository
{
    public async Task AddAsync(Quote quote, CancellationToken cancellationToken)
    {
        context.Quotes.Add(quote);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<Quote?> FindForUpdateAsync(int submissionId, int quoteId, CancellationToken cancellationToken) =>
        context.Quotes.AsTracking()
            .Include(quote => quote.Options)
            .SingleOrDefaultAsync(quote => quote.Id == quoteId && quote.SubmissionId == submissionId, cancellationToken);

    public Task<Quote?> FindAsync(int submissionId, int quoteId, CancellationToken cancellationToken) =>
        context.Quotes.AsNoTracking()
            .Include(quote => quote.Options)
            .SingleOrDefaultAsync(quote => quote.Id == quoteId && quote.SubmissionId == submissionId, cancellationToken);

    public Task<Quote?> FindByOptionAsync(int optionId, CancellationToken cancellationToken) =>
        context.Quotes.AsNoTracking()
            .Include(quote => quote.Options)
            .SingleOrDefaultAsync(quote => quote.Options.Any(option => option.Id == optionId), cancellationToken);

    public async Task SaveAddedOptionAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TrySaveRateChangeOverrideAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
