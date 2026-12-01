using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Application.Quotes;

public interface IQuoteRepository
{
    Task AddAsync(Quote quote, CancellationToken cancellationToken);
}
