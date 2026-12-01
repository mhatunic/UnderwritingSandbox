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
}
