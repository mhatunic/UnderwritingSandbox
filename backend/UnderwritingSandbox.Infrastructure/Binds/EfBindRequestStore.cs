using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Binds;

public sealed class EfBindRequestStore(UnderwritingDbContext context) : IBindRequestStore
{
    public async Task AddAsync(BindRequest request, CancellationToken cancellationToken)
    {
        context.BindRequests.Add(request);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<BindRequest?> FindAsync(int requestId, CancellationToken cancellationToken) =>
        context.BindRequests.AsNoTracking()
            .SingleOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public Task<BindRequest?> FindForUpdateAsync(int requestId, CancellationToken cancellationToken) =>
        context.BindRequests.AsTracking()
            .SingleOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public Task<bool> HasProcessedMessageAsync(string messageId, CancellationToken cancellationToken) =>
        context.InboxMessages.AnyAsync(message => message.MessageId == messageId, cancellationToken);

    public async Task<bool> TrySaveOutcomeAsync(CancellationToken cancellationToken)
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
